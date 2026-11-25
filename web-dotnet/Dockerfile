# --- Etape 1 : compilation (image SDK, lourde, jetee ensuite) ---
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# On copie d'abord le .csproj seul : la restauration NuGet reste en cache
# tant que les dependances ne changent pas.
COPY src/Thermoflux.Web/Thermoflux.Web.csproj src/Thermoflux.Web/
RUN dotnet restore src/Thermoflux.Web/Thermoflux.Web.csproj

COPY src/Thermoflux.Web/ src/Thermoflux.Web/
RUN dotnet publish src/Thermoflux.Web/Thermoflux.Web.csproj -c Release -o /out --no-restore

# --- Etape 2 : execution (image runtime ASP.NET, legere) ---
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /out .

# curl n'est pas dans l'image aspnet : on l'installe (en root, avant de passer
# a l'utilisateur "app") pour le HEALTHCHECK ci-dessous.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Port 8001 (le Python garde le 8000)
ENV ASPNETCORE_URLS=http://+:8001
EXPOSE 8001

# On ne tourne pas en root : "app" est l'utilisateur non-root fourni par l'image
USER app

# Appelle /health toutes les 15 s. "--fail" : curl echoue si la reponse n'est
# pas 2xx (donc si /health renvoie 503). Docker marque alors le conteneur "unhealthy".
HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
  CMD curl --fail --silent http://127.0.0.1:8001/health

ENTRYPOINT ["dotnet", "Thermoflux.Web.dll"]
