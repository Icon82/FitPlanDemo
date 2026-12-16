# --- Frontend (React + Vite) ---
FROM node:22-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./
# La build scrive in ../src/FitPlan.Api/wwwroot
RUN npm run build

# --- Backend (ASP.NET Core) ---
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/FitPlan.Api/FitPlan.Api.csproj src/FitPlan.Api/
RUN dotnet restore src/FitPlan.Api/FitPlan.Api.csproj
COPY src/ src/
COPY --from=web /src/FitPlan.Api/wwwroot src/FitPlan.Api/wwwroot
RUN dotnet publish src/FitPlan.Api/FitPlan.Api.csproj -c Release -o /app --no-restore

# --- Runtime ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Sulle piattaforme PaaS il container è sempre dietro il loro proxy HTTPS: l'IP reale arriva in X-Forwarded-For.
ENV ASPNETCORE_URLS=http://+:8080 \
    ConnectionStrings__Default="Data Source=/app/data/fitplan.db" \
    TZ=Europe/Rome \
    Proxy__TrustForwardedHeaders=true
RUN mkdir -p /app/data && chown -R app:app /app/data
COPY --from=build /app .
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "FitPlan.Api.dll"]
