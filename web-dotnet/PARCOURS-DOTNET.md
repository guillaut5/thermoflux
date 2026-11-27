# Parcours : comprendre les environnements .NET (depuis Java / Gradle)

Chaque exercice se fait **à la main**, dans `C:\tmp\thermoflux\web-dotnet` (ou la
copie de dev), avec une commande, ce qu'on doit voir et ce qu'on en retient.
Coche au fur et à mesure. Les équivalences sont dans
[EQUIVALENCES-SPRINGBOOT.md](EQUIVALENCES-SPRINGBOOT.md).

Le mot « environnement » recouvre trois choses distinctes en .NET :

| | Question | Équivalent Java |
|---|---|---|
| **A. La chaîne d'outils** | Quel SDK compile ? Quel runtime exécute ? Pour quelle cible ? | JDK, JRE, `sourceCompatibility`, toolchains Gradle |
| **B. L'environnement applicatif** | Development, Production, config par environnement | profils Spring (`application-dev.yml`) |
| **C. L'architecture** | Comment découper les projets, les dépendances, les couches | modules Gradle, couches Spring |

## Temps de référence (ta machine, .NET 8.0.428, 2 projets)

| Commande | Durée mesurée |
|---|---|
| `dotnet restore` (dossiers `obj/` vides) | 7,4 s |
| `dotnet build` complet | 14,1 s |
| `dotnet build` sans rien changer | 2,9 s |
| `dotnet test` (23 tests) | 8,2 s |
| `dotnet publish -c Release` | 5,4 s |

Le build « sans rien changer » coûte quand même ~3 s : c'est le démarrage de
MSBuild, pas de la compilation. Ce que fait Gradle avec son daemon, MSBuild le
fait avec un « build server » (voir l'exercice A6).

---

## A. La chaîne d'outils

### A1. SDK, runtime, hôte

```powershell
dotnet --list-sdks
dotnet --list-runtimes
dotnet --info
```

À voir : plusieurs SDK côte à côte (2.1 à 8.0), et des runtimes séparés
(`Microsoft.NETCore.App` et `Microsoft.AspNetCore.App`).
À retenir :
- `dotnet.exe` est un **hôte** qui choisit un SDK ou un runtime ; il n'est pas le compilateur.
- Le **SDK** compile (JDK + Gradle), le **runtime** exécute (JRE).
- ASP.NET Core est un runtime à part de .NET : `aspnet:8.0` contient les deux, `runtime:8.0` seulement le premier.

### A2. Quel SDK est choisi ?

```powershell
dotnet --version                        # 8.0.428 : le plus récent
cd C:\Windows ; dotnet --version        # idem : aucun global.json
```

Puis crée `web-dotnet/global.json` (rien n'impose de le garder) :

```json
{ "sdk": { "version": "5.0.104", "rollForward": "disable" } }
```

`dotnet --version` dans `web-dotnet/` affiche maintenant `5.0.104`, et
`dotnet build` échoue : le projet vise `net8.0`, qu'un SDK 5 ne sait pas
compiler. Remets `8.0.428` (ou `"rollForward": "latestFeature"`).
À retenir : `global.json` joue le rôle de `gradlew` pour **fixer la version
du SDK** ; sans lui, c'est le SDK le plus récent de la machine qui s'applique.

### A3. La cible : `TargetFramework`

Ouvre [Thermoflux.Web.csproj](src/Thermoflux.Web/Thermoflux.Web.csproj) :
`<TargetFramework>net8.0</TargetFramework>`.
C'est le TFM (*target framework moniker*), l'équivalent de
`sourceCompatibility = '17'`. Il détermine les API disponibles **et** les
paquets NuGet acceptables : c'est pour ça que Npgsql 11 (qui exige `net10.0`)
a été refusé avec l'erreur `NU1202`.

### A4. Le chemin d'un paquet NuGet

```powershell
dotnet restore
dir src\Thermoflux.Web\obj\project.assets.json
dir $env:USERPROFILE\.nuget\packages | Select-Object -First 20
```

À voir : `project.assets.json` (le graphe de dépendances résolu) et le cache
global `~\.nuget\packages` (~160 Mo ici, l'équivalent de `~/.gradle/caches`).
Cherche ce qui est tiré **indirectement** :

```powershell
dotnet list src/Thermoflux.Web package --include-transitive
```

**Piège à repérer** : le `.csproj` contient `Version="8.0.*"` (version
flottante). Deux builds à des dates différentes peuvent résoudre deux versions
de Npgsql. Gradle a le même problème avec `42.+`. Remèdes .NET : fixer la
version exacte, ou activer un fichier de verrouillage
(`<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`).

### A5. Ce que contient `bin/`

```powershell
dir src\Thermoflux.Web\bin\Debug\net8.0
type src\Thermoflux.Web\bin\Debug\net8.0\Thermoflux.Web.runtimeconfig.json
```

À voir :
- `Thermoflux.Web.dll` : ton code compilé en IL (le bytecode de .NET).
- `Thermoflux.Web.exe` : un petit lanceur Windows (« apphost »), qui appelle `dotnet`.
- `Thermoflux.Web.runtimeconfig.json` : **quel runtime exige l'appli** (`Microsoft.AspNetCore.App 8.0.0`). C'est le `MANIFEST.MF` + la version de Java requise.
- `Thermoflux.Web.deps.json` : la liste des dll à charger (le classpath).

Lance ensuite le serveur à la main depuis ce dossier (avec les 4 variables
d'environnement de la section 2 du README). Il démarre sans Docker.

### A6. Debug, Release, et le coût d'un build

```powershell
Measure-Command { dotnet build -c Release | Out-Null }     # dossier bin\Release séparé
dotnet build-server shutdown                               # arrête les processus MSBuild gardés en vie
Measure-Command { dotnet build | Out-Null }                # plus lent : tout est redémarré
```

À retenir : `Debug` (par défaut) garde les informations de débogage et
n'optimise pas ; `Release` optimise. On déploie toujours du `Release`. Les
processus MSBuild restent en mémoire après un build pour accélérer le suivant,
comme le daemon Gradle.

### A7. Framework-dependent ou self-contained

```powershell
dotnet publish src/Thermoflux.Web -c Release -o C:\tmp\pub-fd
dotnet publish src/Thermoflux.Web -c Release -r linux-x64 --self-contained -o C:\tmp\pub-sc
dir C:\tmp\pub-fd, C:\tmp\pub-sc | Measure-Object Length -Sum
```

À voir : ~12 dll (quelques Mo) d'un côté, et plus de 70 Mo de l'autre.
- **Framework-dependent** (par défaut) : exige le runtime installé sur la cible. C'est ce que fait notre Dockerfile avec l'image `aspnet`.
- **Self-contained** : embarque le runtime ; pas besoin de l'installer, mais plus gros et à republier à chaque correctif du runtime.
- Le `-r linux-x64` est un **RID** (*runtime identifier*) : on peut compiler pour Linux depuis Windows.

Nettoie ensuite : `Remove-Item -Recurse -Force C:\tmp\pub-fd, C:\tmp\pub-sc`.

### A8. La boucle de développement

```powershell
dotnet watch run --project src/Thermoflux.Web --urls http://127.0.0.1:8001
```

Modifie un fichier `.cs` : l'appli recompile et redémarre seule (≈ Spring
DevTools). Note le temps entre l'enregistrement et la reprise.

---

## B. L'environnement applicatif

### B1. Qui décide « Development » ou « Production » ?

```powershell
dir src\Thermoflux.Web\appsettings*.json, src\Thermoflux.Web\Properties\launchSettings.json
type src\Thermoflux.Web\Properties\launchSettings.json
```

À retenir :
- La variable **`ASPNETCORE_ENVIRONMENT`** vaut `Development`, `Staging` ou `Production`. Sans elle, c'est **Production**.
- `launchSettings.json` ne sert qu'à `dotnet run` et à l'IDE : il met `Development`. Il n'est **jamais** utilisé en déploiement. Notre conteneur Docker tourne donc en Production, sans rien configurer.
- `appsettings.json` est lu toujours ; `appsettings.{Environnement}.json` est lu par-dessus (≈ `application-dev.yml`).

### B2. Les couches de configuration

Ordre de priorité (le dernier gagne) : `appsettings.json` → `appsettings.{Env}.json`
→ secrets utilisateur (Development seulement) → **variables d'environnement**
→ arguments de la ligne de commande.

Essai à la main : ajoute dans `appsettings.json` une clé `"Test": "fichier"`,
puis affiche-la depuis `Program.cs` (une ligne `app.MapGet("/cfg", () => app.Configuration["Test"]);`).
Lance ensuite avec `$env:Test = "variable"` : la valeur change.
Pour une clé imbriquée, on sépare par un **double underscore** : `Logging__LogLevel__Default=Debug`.

### B3. Un défaut à corriger dans notre code

[Settings.cs](src/Thermoflux.Web/Settings.cs) lit `Environment.GetEnvironmentVariable`
directement. Ça marche, mais ça **contourne** tout ce qui précède (fichiers par
environnement, secrets de développement, tests qui surchargent la config).
La façon .NET est `IConfiguration` + `IOptions<Settings>`. Exercice : migrer
`Settings` vers `builder.Configuration.GetSection("Thermoflux").Get<Settings>()`
(les variables d'environnement deviennent `Thermoflux__SecretKey`...) et
comparer. C'est le sujet d'entretien le plus fréquent sur la configuration.

### B4. Les secrets en développement

```powershell
dotnet user-secrets init --project src/Thermoflux.Web
dotnet user-secrets set "Thermoflux:SecretKey" "une-cle-de-32-caracteres-minimum-ici" --project src/Thermoflux.Web
dotnet user-secrets list --project src/Thermoflux.Web
```

Les secrets sont stockés **hors du dépôt** (`%APPDATA%\Microsoft\UserSecrets`)
et ne sont lus qu'en `Development`. En production on passe par des variables
d'environnement ou un coffre-fort.

---

## C. L'architecture

### C1. Découper en projets

Aujourd'hui : 1 projet web + 1 projet de tests. Cible possible (≈ modules Gradle) :

```
src/Thermoflux.Domain/           règles métier pures (statut d'une machine...), aucune dépendance
src/Thermoflux.Infrastructure/   accès base (Npgsql), dépend de Domain
src/Thermoflux.Web/              contrôleurs, auth, Program.cs ; dépend des deux
tests/...
```

Règle d'architecture : **les dépendances pointent vers le Domain**, jamais
l'inverse. En .NET on le fait respecter avec les `ProjectReference` : si
Domain ne référence pas Npgsql, il est impossible d'écrire du SQL dedans, et
le compilateur le refuse.

```powershell
dotnet new classlib -n Thermoflux.Domain -o src/Thermoflux.Domain
dotnet sln add src/Thermoflux.Domain
dotnet add src/Thermoflux.Web reference src/Thermoflux.Domain
```

### C2. Gérer les versions en un seul endroit

Plusieurs projets = plusieurs `Version="..."` à synchroniser. La solution .NET
est un fichier `Directory.Packages.props` à la racine (*Central Package
Management*) : les versions y sont écrites une fois, les `.csproj` ne portent
que le nom. C'est l'équivalent d'un *version catalog* Gradle.

### C3. Faire respecter la qualité par le compilateur

Dans le `.csproj` : `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
(les avertissements de nullabilité cassent le build) et un fichier
`.editorconfig` pour le style. Essaie : retire un `?` quelque part et regarde
le compilateur râler. C'est ton `-Werror` de javac.

### C4. La chaîne complète

Quand les exercices A à C sont faits, tu sais expliquer à l'oral, pour ton
entretien : du code C# → `dotnet build` (MSBuild + Roslyn, IL dans `bin/`) →
`dotnet publish` → image Docker `aspnet:8.0` → `dotnet Thermoflux.Web.dll`,
avec la config qui vient de `appsettings.{Env}.json` et des variables
d'environnement.

---

## Ordre conseillé

1. **A1 à A5** (30 min) : lire et comprendre, aucun code à écrire.
2. **A6 à A8** : sentir les temps de build, la boucle `watch`.
3. **B1 à B4** : l'environnement applicatif ; B3 est un vrai refactoring de code.
4. **C1 à C3** : découper le projet quand l'étape 2 (`/api/dernieres`) sera faite, pour avoir du code à répartir.
