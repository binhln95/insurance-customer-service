# Shortcuts for the local Docker stack. Run `make` or `make help` to list them.
# Read the same .env as docker compose, when there is one.
-include .env
export

COMPOSE := docker compose
DB_USER ?= $(or $(POSTGRES_USER),postgres)
DB_NAME ?= $(or $(POSTGRES_DB),customer)

.DEFAULT_GOAL := help
.PHONY: help env up db run down restart rebuild logs logs-db ps psql reset-db clean test

help: ## List the commands
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  \033[36m%-10s\033[0m %s\n", $$1, $$2}'

env: ## Create .env from .env.example (keeps an existing .env)
	@test -f .env && echo ".env already exists" || (cp .env.example .env && echo "created .env")

up: ## Build and start API + database in the background
	$(COMPOSE) up -d --build
	@echo "API: http://localhost:$${CUSTOMER_API_PORT:-5001}/graphql   DB: localhost:$${CUSTOMER_DB_PORT:-15432}"

db: ## Start only the database (then F5 / make run)
	$(COMPOSE) up -d customer-db

run: db ## Run the API from source against the compose database
	DOTNET_ROLL_FORWARD=Major dotnet run --project src/CustomerService.Api

down: ## Stop and remove the containers (data is kept)
	$(COMPOSE) down

restart: ## Restart the API container (no rebuild)
	$(COMPOSE) restart customer-api

rebuild: ## Rebuild the API image from scratch and restart it
	$(COMPOSE) build --no-cache customer-api
	$(COMPOSE) up -d customer-api

logs: ## Follow the API logs
	$(COMPOSE) logs -f customer-api

logs-db: ## Follow the database logs
	$(COMPOSE) logs -f customer-db

ps: ## Show container status and health
	$(COMPOSE) ps

psql: ## Open psql in the database container
	$(COMPOSE) exec customer-db psql -U $(DB_USER) -d $(DB_NAME)

reset-db: ## DELETE all local data, then start fresh (migrations re-run)
	@read -p "Delete all local customer data? [y/N] " ans && [ "$$ans" = "y" ]
	$(COMPOSE) down -v
	$(COMPOSE) up -d --build

clean: ## Stop everything and delete the volume and the local image
	$(COMPOSE) down -v --rmi local

test: ## Run unit + integration tests (Docker must be running)
	DOTNET_ROLL_FORWARD=Major dotnet test
