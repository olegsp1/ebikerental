FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json ./
RUN npm ci

COPY . .

# The browser talks to the same origin; Caddy proxies /api and /health to the API.
ARG VITE_API_URL=/api
ENV VITE_API_URL=$VITE_API_URL

RUN npm run build

FROM caddy:2-alpine AS runtime

COPY Caddyfile /etc/caddy/Caddyfile
COPY --from=build /app/dist /srv

# /data holds the ACME account and certificates when APP_ADDRESS is a domain.
VOLUME ["/data", "/config"]

EXPOSE 80 443
