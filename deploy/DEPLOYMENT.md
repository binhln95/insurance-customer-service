# Deployment guide: insurance-customer-service

How CustomerService.Api is deployed to the dev environment on AWS: an ECS service with one container, on the platform's shared EC2 instance. It is **internal only**: it has no public port, and other containers reach it as `http://customer:8080` through ECS Service Connect.

The platform (cluster, instance, database, roles) belongs to **insurance-platform-infrastructure**.
That repository also performed this service's first deployment. This repository owns its own
**task definition** and deploys new versions **on its own**, without touching other services.

```
Internet ─► gateway (public :80) ─► http://customer:8080/graphql ─► CustomerService.Api
                                                               │ TLS
                                                RDS PostgreSQL ─ database "customer"
```

## 1. How it works

| File | Role |
|---|---|
| `deploy/service.yaml` | Settings that are the same in every environment: name, port, memory, entry point |
| `deploy/environments/dev.yaml` | Settings for `dev`, deep-merged over `service.yaml`: region, cluster, environment variables, secrets |
| `.github/workflows/ci-cd.yml` | The whole pipeline: build, test, then (on `main`) the platform's reusable workflow `deploy-service.yml` |

On a deploy, the platform's `scripts/deploy-service.sh`:

1. merges the two yaml files;
2. renders an ECS task definition from them (family `insurance-dev-customer`);
3. replaces `{{ssm:...}}` with values published by the infrastructure;
4. builds the image for `linux/amd64`, tagged with the commit SHA, and pushes it to ECR `insurance/customer`;
5. updates the ECS service `customer` in cluster `insurance-dev` and waits until it is stable.

It fails if the new version does not become healthy. The ECS circuit breaker then rolls the service back
to the previous version.

`{{ssm:/insurance/...}}` values come from SSM parameters written by the infrastructure. Secrets in yaml are
**ARNs only**: ECS injects the values when the container starts. Never put a secret value in these files.

## 2. Prerequisites

- The infrastructure is deployed, including the stack `Insurance-dev-Customer`. That stack created this
  service's ECS service, roles, log group, and the deploy role `insurance-dev-deploy-customer`.
- Optional: repository variable `AWS_ACCOUNT_ID` to deploy to another account. Without it, the dev account `925126087404` is used.
- The deploy role must trust both OIDC subject formats GitHub sends (`repo:binhln95/...` and `repo:binhln95@<ownerId>/...@<repoId>`). If a deploy fails with *Not authorized to perform sts:AssumeRoleWithWebIdentity*, redeploy the `Insurance-dev-Customer` stack from the infrastructure repository.

## 3. Set up

Add the files from the [appendix](#appendix-source-files) to this repository and push them to `main`.

## 4. Deploy

**Automatically:** every push to `main` runs **CI/CD**:

```
build ──► test ──► Deploy to dev
```

Pull requests and other branches stop after `test`. On `main`, the deploy jobs run only if the tests pass, and they deploy exactly the commit that was tested. A newer push to `main` waits for the running pipeline instead of cancelling it, so a deployment is never cut off half-way.

**By hand from GitHub:** Actions → **CI/CD** → Run workflow (on `main`). It tests, then deploys.

**From a workstation** (needs Docker running, `jq`, and `yq` v4). Check out
`insurance-platform-infrastructure` next to this repository, then run:

```bash
# Preview the task definition (no build, no AWS changes)
RENDER_ONLY=1 ../insurance-platform-infrastructure/scripts/deploy-service.sh . dev

# Deploy. The working tree must be clean, because the image tag is the commit SHA.
../insurance-platform-infrastructure/scripts/deploy-service.sh . dev
```

## 5. Verify

```bash
aws ecs describe-services --cluster insurance-dev --services customer \
  --query "services[0].deployments[0].[taskDefinition,rolloutState,runningCount]" --output table
aws logs tail /insurance/dev/customer --since 10m
```

The service has no public URL. Check it through the gateway, or from inside the container with ECS Exec:

```bash
TASK=$(aws ecs list-tasks --cluster insurance-dev --service-name customer --query 'taskArns[0]' --output text)
aws ecs execute-command --cluster insurance-dev --task "$TASK" --container customer --interactive \
  --command "dotnet --info"
```

## 6. Changing the deployment

| Change | Where |
|---|---|
| Memory | `container.memoryReservationMiB` / `memoryLimitMiB` in `deploy/service.yaml`. The instance is shared, so check the other services' reservations. |
| Environment variable | `container.environment` in `deploy/environments/dev.yaml`, or in `service.yaml` if it is the same everywhere |
| Secret | `container.secrets` in `deploy/environments/dev.yaml`. The secret must first be created **and granted** to this service in the infrastructure. |

Desired count, Service Connect name and public port are ECS **service** settings. They belong to the
infrastructure, not to this repository.

## 7. Notes

- **Database connection.** The app reads `ConnectionStrings:CustomerDb`. ECS injects the user and password separately (`DB_USER`, `DB_PASSWORD`, from the RDS master secret). The entry point in `service.yaml` builds the connection string in the shell, then starts the app. RDS PostgreSQL 16 requires TLS (`SSL Mode=Require`). Keep `Dockerfile`'s `ENTRYPOINT` in sync with the assembly name used there.
- **Migrations** run at startup (`Database__ApplyMigrationsOnStartup=true`). The service creates its own database `customer` on the first start.
- `ASPNETCORE_ENVIRONMENT=Production`: no development seed data, and no exception details in GraphQL errors.
- **Token validation**: `Jwt__Authority=http://identity:8080`, which is Identity's internal name. `Jwt__RequireHttpsMetadata=false` because that call stays inside the instance. `Jwt:Issuer` and `Jwt:Audience` come from `appsettings.json`.
- **Deploy order**: Identity must be deployed and running first.
- ⚠️ **Known issue (code):** Customer expects RS256 tokens and a JWKS from Identity, but Identity signs with HS256 and serves no JWKS. Authenticated requests are rejected until that is fixed in Identity.

---

## Appendix: source files

### `deploy/service.yaml`

```yaml
# Deployment descriptor of insurance-customer-service (project metadata, not a CloudFormation template).
#
# insurance-platform-infrastructure/scripts/deploy-service.sh turns this file, with
# environments/<env>.yaml merged over it, into an ECS task definition and deploys it to the ECS service
# that the infrastructure created (stack Insurance-<env>-Customer). Run by the deploy-dev job of .github/workflows/ci-cd.yml.
#
# Change memory, environment or secrets here and push to main: the next deploy applies them.
service:
  name: customer
  repository: insurance-customer-service
  healthCheckPath: /health

ecs:
  service: customer
  ecrRepository: insurance/customer

container:
  # Other containers reach it as http://customer:8080 (ECS Service Connect name set by the infrastructure).
  port: 8080
  memoryReservationMiB: 256
  memoryLimitMiB: 512
  # The app reads one connection string, but ECS injects the password on its own (DB_PASSWORD), so the
  # shell assembles the connection string just before it starts the app. RDS PostgreSQL 16 requires TLS.
  entryPoint:
    - sh
    - -c
    - 'export ConnectionStrings__CustomerDb="Host=$DB_HOST;Port=$DB_PORT;Database=$DB_NAME;Username=$DB_USER;Password=$DB_PASSWORD;SSL Mode=Require" && exec dotnet CustomerService.Api.dll'
  environment:
    DB_NAME: customer
```

### `deploy/environments/dev.yaml`

```yaml
# dev environment, merged over ../service.yaml.
# {{ssm:<name>}} is replaced at deploy time with that SSM parameter, written by insurance-platform-infrastructure.
# Never put a secret value here: `secrets` hold ARNs, and ECS injects the values when the container starts.
region: ap-southeast-1

ecs:
  cluster: insurance-dev

container:
  environment:
    ASPNETCORE_ENVIRONMENT: Production
    # No separate migration step yet: the service migrates its own database at startup.
    Database__ApplyMigrationsOnStartup: "true"
    DB_HOST: "{{ssm:/insurance/dev/platform/database/host}}"
    DB_PORT: "{{ssm:/insurance/dev/platform/database/port}}"
    # Signing keys come from Identity over the internal network (Service Connect), never the public gateway.
    Jwt__Authority: http://identity:8080
    Jwt__RequireHttpsMetadata: "false"
  secrets:
    DB_USER: "{{ssm:/insurance/dev/platform/database/secret-arn}}:username::"
    DB_PASSWORD: "{{ssm:/insurance/dev/platform/database/secret-arn}}:password::"
```

### `.github/workflows/ci-cd.yml`

The pipeline file lives in the repository: [`.github/workflows/ci-cd.yml`](../.github/workflows/ci-cd.yml). Its `deploy-dev` job is the deploy step:

```yaml
  deploy-dev:
    name: Deploy to dev
    needs: test
    if: github.event_name != 'pull_request' && github.ref == 'refs/heads/main'
    permissions:
      contents: read
      id-token: write         # GitHub OIDC -> AWS role insurance-dev-deploy-customer
    uses: binhln95/insurance-platform-infrastructure/.github/workflows/deploy-service.yml@main
    with:
      environment: dev
      aws-account-id: ${{ vars.AWS_ACCOUNT_ID || '925126087404' }}
      ref: ${{ github.sha }}
```
