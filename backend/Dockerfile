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

# T-Bank's payment gateway uses a certificate chain anchored in the Russian
# Trusted Root CA, which is not shipped by Ubuntu's ca-certificates package.
COPY backend/certs/russian_trusted_root_ca.crt /usr/local/share/ca-certificates/russian_trusted_root_ca.crt

# curl is only needed for the container healthcheck. Google Chrome renders the HTML
# contract template to PDF; Ubuntu 24.04's `chromium` package is only a snap shim
# that cannot run in a container, so install the official .deb instead. The fonts
# cover Cyrillic and Arial-compatible metrics.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates \
        curl \
        fonts-liberation \
        fonts-dejavu-core \
    && update-ca-certificates \
    && curl -fsSL -o /tmp/google-chrome.deb \
        https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb \
    && apt-get install -y --no-install-recommends /tmp/google-chrome.deb \
    && rm -f /tmp/google-chrome.deb \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build --chown=app:app /app/publish ./

# Uploaded photos and documents live outside PostgreSQL. The .keep files make
# Docker initialise the named volumes with the app user's ownership.
RUN mkdir -p /app/uploads/bikes /app/uploads/documents /app/uploads/receipts \
    && touch /app/uploads/bikes/.keep /app/uploads/documents/.keep /app/uploads/receipts/.keep \
    && chown -R app:app /app/uploads

USER app
EXPOSE 8080

ENTRYPOINT ["dotnet", "EBikeRental.Api.dll"]
