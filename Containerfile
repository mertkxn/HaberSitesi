# Multi-stage Containerfile for SonGun (ASP.NET Core 10.0)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore dependencies first to leverage layer caching
COPY SonGun.csproj ./
RUN dotnet restore SonGun.csproj

# Copy remaining source files and publish release build
COPY . ./
RUN dotnet publish SonGun.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Prepare persistent data directory and ensure non-root ownership for /app and /app/data
RUN mkdir -p /app/data && chown -R "$APP_UID:$APP_UID" /app /app/data
COPY --from=build --chown=$APP_UID:$APP_UID /app/publish ./

ENV ASPNETCORE_HTTP_PORTS=8080
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/songun.db"

EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "SonGun.dll"]
