# syntax=docker/dockerfile:1

# Build with the SDK pinned in global.json (10.0.4xx); it compiles the net8.0 projects.
# The runtime stage below stays on ASP.NET Core 8, the framework the app targets.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first to leverage layer caching
COPY global.json Directory.Build.props ./
COPY src/CustomerService.Api/CustomerService.Api.csproj src/CustomerService.Api/
COPY src/CustomerService.Application/CustomerService.Application.csproj src/CustomerService.Application/
COPY src/CustomerService.Domain/CustomerService.Domain.csproj src/CustomerService.Domain/
COPY src/CustomerService.Infrastructure/CustomerService.Infrastructure.csproj src/CustomerService.Infrastructure/
RUN dotnet restore src/CustomerService.Api/CustomerService.Api.csproj

COPY src/ src/
RUN dotnet publish src/CustomerService.Api/CustomerService.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
USER app
ENTRYPOINT ["dotnet", "CustomerService.Api.dll"]
