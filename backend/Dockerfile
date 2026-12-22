# Build context: repository root (the solution and embedded HTML contract template live there).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    NUGET_XMLDOC_MODE=skip

COPY . .

RUN dotnet restore backend/src/EBikeRental.Api/EBikeRental.Api.csproj
RUN dotnet publish backend/src/EBikeRental.Api/EBikeRental.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0

# curl is only needed for the container healthcheck. Chromium renders the HTML
# contract template to PDF; the fonts cover Cyrillic and Arial-compatible metrics.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        curl \
        chromium \
        fonts-liberation \
        fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build --chown=app:app /app/publish ./

# Uploaded photos and documents live outside PostgreSQL. The .keep files make
# Docker initialise the named volumes with the app user's ownership.
RUN mkdir -p /app/uploads/bikes /app/uploads/documents \
    && touch /app/uploads/bikes/.keep /app/uploads/documents/.keep \
    && chown -R app:app /app/uploads

USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "EBikeRental.Api.dll"]
