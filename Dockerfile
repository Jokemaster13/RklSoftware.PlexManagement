# syntax=docker/dockerfile:1
FROM node:22-alpine AS client
WORKDIR /web/ClientApp
COPY src/RKLSoftware.PlexManagement.Web/ClientApp/package*.json ./
RUN npm ci
COPY src/RKLSoftware.PlexManagement.Web/ClientApp/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/ ./src/
COPY --from=client /web/wwwroot/dist/ ./src/RKLSoftware.PlexManagement.Web/wwwroot/dist/
RUN dotnet publish src/RKLSoftware.PlexManagement.Web/RKLSoftware.PlexManagement.Web.csproj \
    -c Release -o /app/publish --no-self-contained -p:SkipWebpack=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && adduser --disabled-password --gecos "" appuser \
    && mkdir -p /app/data /app/logs
COPY --from=build /app/publish ./
RUN chown -R appuser:appuser /app/data /app/logs
USER appuser
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=25s --retries=3 \
  CMD curl -fsS http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["dotnet", "RKLSoftware.PlexManagement.Web.dll"]
