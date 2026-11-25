# web-dotnet : le serveur web en C# (ASP.NET Core, .NET 8)

Version C# du serveur web de `web/` (FastAPI). Elle sert à comparer les
implémentations et à apprendre .NET. Elle lit la même base PostgreSQL, avec les
mêmes variables d'environnement, et ne crée ni ne modifie aucune table
(le schéma appartient à Alembic, dans `db/`).

**État actuel (étape 1)** : seule la route `GET /health` existe.
Les routes de login et `/api/dernieres` viendront aux étapes suivantes.

## Structure

```
web-dotnet/
├── Thermoflux.sln                        solution : liste les projets (≈ settings.gradle avec ses include)
├── Dockerfile                            construit l'image Docker
├── .dockerignore                         fichiers exclus du contexte de build Docker
├── src/Thermoflux.Web/                   le serveur
│   ├── Thermoflux.Web.csproj             un module : dépendances et options (≈ le build.gradle d'un module)
│   ├── Program.cs                        point d'entrée : configure l'appli et déclare les routes
│   └── Settings.cs                       lit les variables d'environnement
└── tests/Thermoflux.Web.Tests/           tests xUnit (≈ JUnit ; son propre .csproj, comme un module de test)
```

## Équivalences avec Gradle

| .NET | Gradle / Java |
|---|---|
| `.sln` | `settings.gradle` : liste les modules du build |
| `.csproj` | `build.gradle` d'un module (mais en XML, déclaratif, sans script Groovy/Kotlin) |
| `<PackageReference Include="Npgsql" Version="8.0.*" />` | `implementation 'org.postgresql:postgresql:42.+'` |
| `<ProjectReference>` (tests vers serveur) | `testImplementation project(':serveur')` |
| NuGet (nuget.org) | Maven Central |
| SDK .NET (commande `dotnet`) | JDK + Gradle réunis : un seul outil compile, teste et empaquette |
| Runtime .NET (`aspnet:8.0`) | JRE |
| `dotnet restore` | résolution des dépendances (Gradle la fait seul au `build`) |
| `dotnet build` | `gradle build -x test` (ou `classes`) |
| `dotnet test` | `gradle test` |
| `dotnet run` | `gradle bootRun` (Spring Boot) |
| `dotnet publish` | `gradle bootJar` / `installDist` : produit ce qu'on déploie |
| `bin/` et `obj/` | `build/` |
| `Program.cs` | la classe avec `main()` annotée `@SpringBootApplication` |
| `Settings.cs` + variables d'environnement | `application.yml` + `@ConfigurationProperties` |

Deux différences à retenir :

- **Pas de wrapper.** Gradle a `gradlew` qui fixe sa version dans le projet. En .NET,
  la version du SDK vient de la machine, sauf si un fichier `global.json` la fixe.
- **Pas de langage de build.** Un `.csproj` est une liste de propriétés, pas un
  script : on n'y écrit ni tâche ni condition compliquée.

Vocabulaire : un **SDK** compile (commande `dotnet`), un **runtime** exécute.
Un **paquet NuGet** est une dépendance.

## Prérequis

- SDK .NET 8 : `dotnet --version` doit afficher `8.x`.
  Plusieurs SDK peuvent cohabiter sur la machine ; `dotnet --list-sdks` les liste.
- Docker, pour construire l'image et lancer PostgreSQL.

## 1. Compiler et tester à la main

Toutes les commandes se lancent depuis le dossier `web-dotnet/`.

```powershell
dotnet restore                  # télécharge les paquets NuGet (la résolution de dépendances de Gradle)
dotnet build                    # compile ; les .dll arrivent dans src/Thermoflux.Web/bin/Debug/net8.0/
dotnet test                     # compile puis lance les tests xUnit
```

`dotnet build` et `dotnet test` font déjà un `restore` si besoin : la commande
séparée sert surtout à comprendre ce qui se passe.

## 2. Lancer le serveur sur ta machine (sans Docker)

Le serveur a besoin d'une base PostgreSQL joignable. Il refuse de démarrer
si une variable obligatoire manque.

```powershell
# L'hôte est "localhost" et le port celui publié par Docker côté machine (voir INSTALL.md),
# car on est ici hors du réseau Docker.
$env:DATABASE_URL      = "postgresql://thermoflux:MOT_DE_PASSE@localhost:5433/thermoflux"
$env:WEB_USER          = "admin"
$env:WEB_PASSWORD_HASH = "scrypt:..."          # voir INSTALL.md, section 8
$env:SECRET_KEY        = "une-chaine-de-32-caracteres-minimum"

dotnet run --project src/Thermoflux.Web --urls http://127.0.0.1:8001
```

Dans un autre terminal :

```powershell
curl http://127.0.0.1:8001/health
```

- `{"status":"ok"}` : le serveur tourne et joint la base.
- `{"status":"degraded"}` avec le code 503 : le serveur tourne mais la base est injoignable.

`Ctrl+C` arrête le serveur. Les variables `$env:...` n'existent que dans le
terminal courant.

## 3. Construire l'image Docker

```powershell
docker build -t thermoflux-web-dotnet web-dotnet
```

Le Dockerfile a deux étapes :

1. **build** : image SDK (lourde). Copie d'abord le `.csproj` seul et lance
   `dotnet restore` : tant que les dépendances ne changent pas, Docker réutilise
   ce cache. Puis copie le code et lance `dotnet publish`, qui produit les
   fichiers prêts à exécuter dans `/out`.
2. **exécution** : image runtime ASP.NET (légère, sans compilateur). On y copie
   seulement `/out`. Seule cette image est gardée.

On installe aussi `curl` dans l'image finale, pour le `HEALTHCHECK` qui appelle `/health`.

## 4. Déployer (lancer le conteneur)

Le conteneur se lance sur le même réseau Docker que PostgreSQL, avec les mêmes
variables que la version Python. Port **8001** (le Python garde le 8000).

```powershell
docker run -d --name web-dotnet --network thermoflux-dev -p 127.0.0.1:8001:8001 `
  -e DATABASE_URL=$DATABASE_URL -e WEB_USER=$WEB_USER `
  -e WEB_PASSWORD_HASH=$WEB_PASSWORD_HASH -e SECRET_KEY=$SECRET_KEY `
  thermoflux-web-dotnet
```

Dans ce cas `DATABASE_URL` pointe sur l'hôte `postgres` (nom du service sur le
réseau Docker) et le port interne `5432`, comme dans INSTALL.md.

Vérifier :

```powershell
curl http://127.0.0.1:8001/health
docker ps                         # la colonne STATUS passe à "healthy" après quelques secondes
docker logs web-dotnet            # logs du serveur
```

Arrêter et supprimer :

```powershell
docker stop web-dotnet
docker rm web-dotnet
```

Après une modification du code : relancer `docker build`, puis `docker stop`,
`docker rm` et `docker run`. Un conteneur existant n'utilise jamais une image
reconstruite tant qu'il n'est pas recréé.

## Variables d'environnement

| Variable | Obligatoire | Défaut | Rôle |
|---|---|---|---|
| `DATABASE_URL` | oui | | URI PostgreSQL `postgresql://user:mdp@hote:port/base` |
| `WEB_USER` | oui | | nom de l'utilisateur unique |
| `WEB_PASSWORD_HASH` | oui | | hash scrypt du mot de passe |
| `SECRET_KEY` | oui | | clé de signature des cookies, 32 caractères minimum |
| `OFFLINE_AFTER_S` | non | `30` | secondes sans mesure avant « hors ligne » |
| `TEMP_WARN_C` | non | `55` | seuil « chaud » |
| `TEMP_ALERT_C` | non | `60` | seuil « alerte » |
| `COOKIE_SECURE` | non | `false` | `true` derrière HTTPS |

## Points d'attention

- **Npgsql en version 8.x.** La version 11 exige .NET 10 ; sur .NET 8, NuGet la
  refuse (erreur `NU1202`). Rester sur `8.0.*`.
- **`DATABASE_URL` est convertie.** Npgsql attend `Host=...;Username=...`, pas
  une URI. `Settings.ToConnectionString` fait la conversion.
- **Un pool de connexions partagé.** `NpgsqlDataSource` est créé une fois pour
  toute l'appli, alors que la version Python ouvre une connexion par requête.
- **Ne jamais committer `bin/` ni `obj/`** : ce sont des dossiers générés,
  déjà dans le `.gitignore`.
