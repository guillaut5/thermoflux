# Spring Boot ↔ ASP.NET Core : les équivalences

Pour un développeur Java / Spring Boot / Gradle qui apprend C#. Les exemples
viennent de ce projet (`web-dotnet/`) et de `agriscope-web-springboot`.

## 1. Le build

| Gradle / Java | .NET |
|---|---|
| `settings.gradle` (liste des modules) | `Thermoflux.sln` |
| `build.gradle` d'un module | `*.csproj` (XML déclaratif, pas de script) |
| `gradle.properties` | `Directory.Build.props` (propriétés partagées) |
| `gradlew` (version de Gradle fixée dans le projet) | `global.json` (fixe la version du SDK, facultatif) |
| `implementation 'org.postgresql:postgresql:42.7.1'` | `<PackageReference Include="Npgsql" Version="8.0.*" />` |
| `implementation project(':core')` | `<ProjectReference Include="..\Core\Core.csproj" />` |
| Maven Central | nuget.org |
| `gradle build` | `dotnet build` |
| `gradle test` | `dotnet test` |
| `gradle bootRun` | `dotnet run --project src/Thermoflux.Web` |
| `gradle bootJar` (un jar « gras » avec tout dedans) | `dotnet publish -c Release -o publish` (un **dossier** : `Thermoflux.Web.dll` + les dll des paquets) |
| `java -jar app.jar` | `dotnet Thermoflux.Web.dll` |
| JDK / JRE | SDK .NET / runtime .NET (image Docker `aspnet`) |
| `build/` | `bin/` et `obj/` |

Ajouter une dépendance se fait par la commande, pas en éditant le fichier :

```powershell
dotnet add src/Thermoflux.Web package BouncyCastle.Cryptography
```

## 2. Un contrôleur REST

Java (`AuthController.java`) :

```java
@RestController
@RequestMapping("/api/auth")
public class AuthController {
    @Autowired private AuthService authService;

    @PostMapping("/login")
    public ResponseEntity<AuthResponseDto> login(@Valid @RequestBody LoginDto dto) {
        return ResponseEntity.ok(authService.login(dto));
    }
}
```

C# ([AuthController.cs](src/Thermoflux.Web/Auth/AuthController.cs)) :

```csharp
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly JwtTokenService _tokens;
    public AuthController(JwtTokenService tokens) { _tokens = tokens; }

    [HttpPost("login")]
    public ActionResult<LoginResponse> Login([FromBody] LoginRequest request)
    {
        return Ok(new LoginResponse(...));
    }
}
```

| Spring | ASP.NET Core |
|---|---|
| `@RestController` | `[ApiController]` + héritage de `ControllerBase` |
| `@RequestMapping("/api/auth")` | `[Route("api/auth")]` |
| `@GetMapping("/{id}")`, `@PostMapping`, `@PutMapping`, `@PatchMapping`, `@DeleteMapping` | `[HttpGet("{id}")]`, `[HttpPost]`, `[HttpPut]`, `[HttpPatch]`, `[HttpDelete]` |
| `@PathVariable Long id` | paramètre `long id` (lié par le nom dans la route) ; `{id:long}` pour imposer le type |
| `@RequestParam` | `[FromQuery]` |
| `@RequestHeader` | `[FromHeader]` |
| `@RequestBody` | `[FromBody]` (implicite avec `[ApiController]` pour un objet) |
| `ResponseEntity.ok(x)` | `Ok(x)` |
| `ResponseEntity.status(CREATED).body(x)` | `StatusCode(201, x)` ou `CreatedAtAction(...)` |
| `ResponseEntity.noContent().build()` | `NoContent()` |
| `@Valid` + `@NotBlank` (`jakarta.validation`) | `[Required]` (`System.ComponentModel.DataAnnotations`) ; la validation est automatique avec `[ApiController]` |
| `@PreAuthorize`, `anyRequest().authenticated()` | `[Authorize]` |
| `@Tag`, `@Operation` (springdoc) | Swashbuckle / OpenAPI (pas encore ajouté ici) |

Une différence de forme : en Java, `AuthService` est une interface avec une
`AuthServiceImpl`. En C# on peut faire pareil (`IAuthService` + `AuthService`),
mais on n'écrit une interface que si on en a besoin (tests, plusieurs
implémentations). Ici `JwtTokenService` est une classe directe.

## 3. L'injection de dépendances

| Spring | ASP.NET Core |
|---|---|
| `@Service`, `@Component` détectés automatiquement (scan) | **enregistrement explicite** dans `Program.cs` : pas de scan par défaut |
| `@Autowired` sur un champ | à éviter ; comme en Spring, préférer le constructeur |
| injection par constructeur | identique : les paramètres du constructeur sont fournis par le conteneur |
| scope singleton (par défaut) | `AddSingleton<T>()` : une instance pour toute l'appli |
| `@RequestScope` | `AddScoped<T>()` : une instance par requête HTTP |
| `@Scope("prototype")` | `AddTransient<T>()` : une nouvelle instance à chaque demande |
| `@Bean` dans une `@Configuration` | `builder.Services.AddXxx(...)` dans `Program.cs` |

**Piège** : un service `Singleton` ne doit pas dépendre d'un service `Scoped`
(il garderait une instance qui devrait mourir à la fin de la requête).

```csharp
builder.Services.AddSingleton(settings);           // un objet déjà créé
builder.Services.AddSingleton<JwtTokenService>();  // classe créée par le conteneur
```

## 4. La configuration

| Spring | .NET |
|---|---|
| `application.properties` / `.yml` | `appsettings.json` |
| `application-dev.yml` + profil `dev` | `appsettings.Development.json` + variable `ASPNETCORE_ENVIRONMENT=Development` |
| `@Value("${x}")` | `builder.Configuration["x"]` |
| `@ConfigurationProperties` | `IOptions<T>` (liée à une section de `appsettings.json`) |
| variable d'environnement `SERVER_PORT` | variable `ASPNETCORE_URLS` ; la config lit aussi les variables d'environnement |

Ici on a choisi plus simple : [Settings.cs](src/Thermoflux.Web/Settings.cs) lit
les variables d'environnement et échoue au démarrage si l'une manque.
`IOptions<T>` est la façon « standard », à connaître pour l'entretien.

## 5. La gestion des erreurs

Java (`AgspGlobalExceptionHandler`) :

```java
@RestControllerAdvice
public class AgspGlobalExceptionHandler {
    @ExceptionHandler(IllegalArgumentException.class)
    public ResponseEntity<Map<String,Object>> handle(IllegalArgumentException ex, HttpServletRequest req) { ... }
}
```

C# ([ApiExceptionHandler.cs](src/Thermoflux.Web/Errors/ApiExceptionHandler.cs)) :

```csharp
public class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // un switch sur le type de l'exception, puis on écrit la réponse JSON
    }
}
```

| Spring | ASP.NET Core |
|---|---|
| un `@ExceptionHandler` par type d'exception | **un seul** `TryHandleAsync` avec un `switch` sur le type |
| `@RestControllerAdvice` | `IExceptionHandler` + `AddExceptionHandler<T>()` + `app.UseExceptionHandler()` |
| `IllegalArgumentException` → 400 | `ArgumentException` → 400 |
| `NoSuchElementException` → 404 | `KeyNotFoundException` → 404 (convention) |
| `AuthenticationException` → 401 | `UnauthorizedAccessException` → 401 (ici) |
| `JwtAuthenticationEntryPoint` | `JwtBearerEvents.OnChallenge` dans `Program.cs` |
| `AccessDeniedHandler` | `JwtBearerEvents.OnForbidden` |

Autre différence : en Java, les exceptions vérifiées (`throws`) existent. En C#
il n'y en a pas : toute exception est « non vérifiée ».

## 6. La sécurité JWT

| Spring Security | ASP.NET Core |
|---|---|
| `SecurityFilterChain` | l'ordre des `app.Use...()` dans `Program.cs` |
| `JwtAuthenticationFilter extends OncePerRequestFilter` | middleware ; ici fourni par `AddJwtBearer(...)` |
| `http.csrf(disable)` + `STATELESS` | rien à faire : le JWT dans un en-tête n'a pas de session ni de CSRF |
| `requestMatchers("/api/auth/login").permitAll()` | tout est ouvert par défaut ; `[Authorize]` ferme une route |
| `BCryptPasswordEncoder` | ici scrypt via BouncyCastle ([ScryptPasswordHasher.cs](src/Thermoflux.Web/Auth/ScryptPasswordHasher.cs)) ; il n'y a pas de hasher scrypt dans le framework |
| `jjwt` (`Jwts.builder()`) | `JwtSecurityTokenHandler` ([JwtTokenService.cs](src/Thermoflux.Web/Auth/JwtTokenService.cs)) |
| `SecurityContextHolder.getContext()` | la propriété `User` du contrôleur (`User.Identity.Name`) |

**Ordre à retenir** : `UseExceptionHandler()` → `UseAuthentication()` →
`UseAuthorization()` → `MapControllers()`. Changer l'ordre casse la sécurité
sans message d'erreur.

**Sens inverse par défaut** : en Spring Security, tout est fermé et on ouvre ;
en ASP.NET Core, tout est ouvert et on ferme avec `[Authorize]`. Un oubli de
`[Authorize]` laisse une route publique.

## 7. La base de données

| Spring / Hibernate | .NET |
|---|---|
| `DataSource` (pool dbcp) | `NpgsqlDataSource` (pool intégré) |
| `JdbcTemplate` / SQL natif | Npgsql directement, ou Dapper |
| JPA / Hibernate | Entity Framework Core |
| `@Entity` + `@Table` | une classe + `DbSet<T>` dans un `DbContext` |
| `JpaRepository<T, ID>` | `DbSet<T>` (et ses méthodes LINQ) |
| `@Transactional` | `SaveChanges()` (une unité de travail) ou `BeginTransaction()` |
| `spring.jpa.hibernate.ddl-auto` | `dotnet ef migrations` (ici Alembic garde le schéma : EF Core en lecture seule) |

## 8. Le langage

| Java | C# |
|---|---|
| `record Point(int x, int y)` | `record Point(int X, int Y)` (propriétés en MajusculeInitiale) |
| getters/setters, Lombok | propriétés : `public string Name { get; set; }` |
| `Optional<T>` | `T?` (type nullable) ; `string?` accepte null, `string` non (avertissement du compilateur) |
| streams : `.filter().map().collect()` | LINQ : `.Where().Select().ToList()` |
| `CompletableFuture<T>` | `Task<T>` avec `async` / `await` |
| `List<String>` | `List<string>` (`string` en minuscule) |
| `s1.equals(s2)` | `s1 == s2` compare le contenu des chaînes |
| `String.format("%s", x)` | interpolation : `$"valeur {x}"` |
| `final` | `readonly` (champ) ou `const` (constante) |
| `package a.b` | `namespace A.B;` |
| `import a.b.C` | `using A.B;` |
| `Object` | `object` |
| `instanceof X x` | `is X x` |
| classe sans modificateur : visible dans le package | classe sans modificateur : **`internal`** (visible dans le projet) ; un membre sans modificateur est `private` |
| nommage `maMethode` | nommage `MaMethode` (méthodes et propriétés en PascalCase) |

**`async` partout** : en Spring MVC classique le code est bloquant. En ASP.NET
Core, tout ce qui attend la base ou le réseau s'écrit en `async` / `await`
(`ExecuteScalarAsync` dans `/health`). Ne jamais écrire `.Result` ni `.Wait()`.

## 9. Les logs

```java
logger.info("login success for [{}]", username);       // SLF4J
```

```csharp
_log.LogInformation("Connexion de {Username}", username);   // ILogger
```

Les `{Username}` d'`ILogger` sont des **modèles nommés**, pas de
l'interpolation : on écrit `LogInformation("x {Nom}", valeur)` et jamais
`LogInformation($"x {valeur}")`. Le nom devient un champ exploitable dans les
outils de logs.

## 10. Les tests

| JUnit / Spring | xUnit |
|---|---|
| `@Test` | `[Fact]` |
| `@ParameterizedTest` + `@ValueSource` | `[Theory]` + `[InlineData(...)]` |
| `assertEquals(a, b)` | `Assert.Equal(a, b)` |
| `assertThrows(...)` | `Assert.Throws<T>(() => ...)` |
| `@SpringBootTest` + `MockMvc` | `WebApplicationFactory<Program>` + `HttpClient` (voir [AuthEndpointsTests.cs](tests/Thermoflux.Web.Tests/AuthEndpointsTests.cs)) |
| `@BeforeEach` | le constructeur de la classe de tests (xUnit crée une instance par test) |
| `@BeforeAll` partagé | `IClassFixture<T>` (voir `ApiFactory`) |
| Mockito | Moq ou NSubstitute |

## 11. Le déploiement

| Spring Boot | ASP.NET Core |
|---|---|
| jar exécutable + `java -jar` | dossier publié + `dotnet Thermoflux.Web.dll` |
| `server.port=8282` | `ASPNETCORE_URLS=http://+:8001` |
| `server.servlet.context-path=/core-api` | `app.UsePathBase("/core-api")` |
| `spring-boot-starter-actuator` (`/actuator/health`) | `AddHealthChecks()` + `MapHealthChecks("/health")` (ici écrit à la main) |
| unité systemd lançant `java -jar` | unité systemd lançant `dotnet Thermoflux.Web.dll` |
| image `eclipse-temurin` | image `mcr.microsoft.com/dotnet/aspnet:8.0` |

## 12. Les pièges déjà rencontrés dans ce projet

- **`[Required]` sur un `record`** : l'attribut va sur le paramètre du
  constructeur, pas sur la propriété (`[property: Required]` plante au runtime
  avec un 500).
- **Npgsql 11 exige .NET 10** : sur .NET 8, rester sur Npgsql `8.0.*`.
- **`AddNpgsqlDataSource`** vient du paquet séparé `Npgsql.DependencyInjection`.
- **`UseExceptionHandler()` sans argument** demande aussi `AddProblemDetails()`.
