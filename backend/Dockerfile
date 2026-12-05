# Context: backend/ (Railway root directory and compose build context).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN dotnet publish src/FourLingo.Api/FourLingo.Api.csproj \
    --configuration Release \
    --output /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080

# SQLite lives on a mounted volume (compose volume, platform disk); the CLI is
# used by the backup procedure in docs/DEPLOY.md.
RUN apt-get update \
    && apt-get install -y --no-install-recommends sqlite3 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data

COPY --from=build /app/publish .

# Listen on the port the platform injects (Railway's PORT), 8080 by default.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet FourLingo.Api.dll"]
