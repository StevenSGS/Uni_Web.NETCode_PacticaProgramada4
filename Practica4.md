# Práctica programada 4: pruebas y seguridad del API

Steven García Sobalvarro, carnet 119200640. Curso SC-701, Programación Avanzada Web (.NET).

Las pruebas unitarias viven en `Pruebas/Flujo/` (xUnit + Moq) y las de integración en
`Pruebas.Integracion/` (`WebApplicationFactory<Program>`). Todo corre con `dotnet test` en la raíz.

## Parte C: investigación

### 1. La sal y las iteraciones de PBKDF2

La sal son bytes aleatorios que se agregan a la contraseña antes de calcular el hash y se guardan
junto a él (`iteraciones.sal.hash` en nuestro formato). Evita los ataques con tablas precalculadas
(rainbow tables) y los ataques de diccionario masivos: dos usuarios con la misma clave obtienen
hashes distintos, así que el atacante no puede calcular un hash una vez y compararlo contra toda la
base. La guía de OWASP recomienda hoy 600 000 iteraciones de PBKDF2-HMAC-SHA256; nuestro código usa
100 000, que era el valor anterior de la guía. Subirlo es cambiar la constante `Iteraciones`, y el
formato guardado ya incluye el número para poder verificar hashes viejos.
Fuente: https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html

### 2. JWT contra cookie de sesión

Un JWT lo firma el servidor y lo lleva el cliente; el servidor no guarda estado, así que escala bien
y sirve para varios servicios o para un móvil. Su riesgo: no se puede revocar antes de que expire;
si lo roban, sirve hasta el `exp` (60 minutos en nuestro caso) y no hay forma de invalidarlo salvo
cambiar la clave de firma. Una cookie de sesión guarda solo un identificador y el estado vive en el
servidor, de modo que cerrar sesión invalida de inmediato; el costo es que el servidor debe recordar
cada sesión y compartirla si hay varias instancias. Nuestro MVC combina las dos: la cookie del MVC
guarda el token del API dentro.
Fuente: https://learn.microsoft.com/en-us/entra/identity-platform/security-tokens

### 3. Qué es un claim

Un claim es una afirmación sobre el sujeto del token, escrita como par nombre/valor firmado por el
emisor. `GeneradorTokenJwt` pone cuatro: `NameIdentifier` (el id del usuario), `Name` (el nombre),
`Email` (el correo) y `Role` (el rol en texto: `Admin`, `Agente` o `Supervisor`); este último es el
que consulta `[Authorize(Roles = ...)]`. Una contraseña o su hash nunca van dentro porque el cuerpo
del JWT viaja solo en Base64Url, no cifrado: cualquiera que vea el token lo lee, y el token pasa por
registros, proxies y el navegador. Además el token no debe servir como credencial reusable: quien lo
tiene ya está autenticado sin necesidad de la clave.
Fuente: https://learn.microsoft.com/en-us/aspnet/core/security/authentication/claims

### 4. 401 contra 403

El 401 dice "no sé quién eres" y exige autenticarse; el 403 dice "sé quién eres, pero no puedes". En
nuestras evidencias, `PUT /api/clientes/1` sin cabecera `Authorization` devuelve 401 porque no hay
token que validar. Con el token de `agente@soporte.local` devuelve 403: el token es válido y el rol
Agente existe, pero `Actualizar` solo admite `Admin` y `Supervisor`. Con los tokens de Supervisor y
Admin responde 204, porque el rol sí está autorizado. Ese es el detalle práctico: en el 403 volver a
iniciar sesión no cambia nada, lo que falta es permiso.
Fuente: https://developer.mozilla.org/en-US/docs/Web/HTTP/Status/403

### 5. Por qué la clave de firma no va en `appsettings.json`

Porque `appsettings.json` se versiona en Git: cualquiera con acceso al repositorio podría firmar
tokens con el rol que quisiera y el API los aceptaría como legítimos. En desarrollo la clave vive en
User Secrets (`dotnet user-secrets set "Jwt:Clave" ...`), que guarda el valor fuera de la carpeta del
proyecto, en el perfil del usuario. En un servidor real se guarda en un almacén de secretos
administrado: Azure Key Vault, AWS Secrets Manager o una variable de entorno inyectada por el
pipeline (en Azure, `Jwt__Clave` en la configuración de la Web App), con rotación y acceso auditado.
El código solo la lee por configuración, nunca la contiene.
Fuente: https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets

## Parte A y B: qué se hizo

| Archivo | Qué prueba o cambia |
|---|---|
| `Pruebas/Flujo/HasherPasswordTests.cs` | 5 pruebas de `HasherPassword`: no devuelve el texto plano, dos hashes distintos con la misma clave, `Verificar` con la correcta, con la incorrecta y con un hash corrupto. |
| `Pruebas/Flujo/AutenticacionFlujoTests.cs` | 5 pruebas del login con `IUsuarioDA` e `IGeneradorToken` simulados: sesión correcta, correo inexistente, clave incorrecta, usuario inactivo y normalización del correo. |
| `Pruebas/Flujo/EtiquetaFlujoTests.cs` | 3 pruebas de `EtiquetaFlujo`: recorte del nombre y color en minúscula, nombre repetido sin guardar y etiqueta inexistente. |
| `Abstracciones/Seguridad/Usuario.cs` | `RolUsuario` pasa a `{ Agente, Admin, Supervisor }`. El rol se guarda como texto, así que no hace falta migración. |
| `DA/Semilla/SemillaDatos.cs` | Semilla idempotente POR CORREO: crea solo los usuarios que falten, incluido `supervisor@soporte.local`. |
| `API/Controllers/ClientesController.cs` | `Actualizar` (PUT) exige Admin o Supervisor, con los `ProducesResponseType` de 401 y 403. |
| `API/API.http` | Sección con las cuatro peticiones del PUT y `# @name loginSupervisor`. |

## Extra: pruebas de integración

`Pruebas.Integracion/` arranca el API en memoria con `WebApplicationFactory<Program>` y comprueba dos
cosas: que un login con credenciales incorrectas devuelve 401 en `application/problem+json` con
`title` "Credenciales inválidas" y `detail`, y que una ruta protegida sin token devuelve 401.

Lo que hubo que investigar y los problemas encontrados:

- `WebApplicationFactory<T>` necesita un tipo público del ensamblado del API. Como `Program` era una
  clase interna generada por el compilador, se agregó `public partial class Program { }` al final de
  `API/Program.cs`.
- El API arranca con `Base:MigrarAlIniciar = true`, lo que intentaría migrar una base real. En la
  fábrica se sobreescribe con `false` y se pone una cadena de conexión de mentira, así el `DbContext`
  nunca se conecta.
- Con `Seguridad:Exigir = false` el `FallbackPolicy` no existe y la ruta protegida no devolvería 401,
  así que la fábrica fija `Seguridad:Exigir = true` y una `Jwt:Clave` de prueba de más de 32
  caracteres, solo para el test.
- El login consulta `IUsuarioDA`; sin base de datos habría fallado. Se reemplaza con
  `ConfigureTestServices` + `RemoveAll<IUsuarioDA>()` por un simulacro de Moq.
- `ConfigureTestServices` no es visible desde `IWebHostBuilder` sin `using Microsoft.AspNetCore.TestHost`.
- Comprobación: las dos pruebas pasan igual con el contenedor de SQL Server detenido, es decir, no
  dependen de la base ni de la red.

## Evidencias

Las cuatro respuestas del `PUT /api/clientes/1` (cliente con `Id = 1`, "Ana Pérez", de la semilla)
capturadas contra el API en `http://localhost:5190`:

| Archivo | Qué muestra |
|---|---|
| [p4-put-sin-token-401.png](docs/evidencia/p4-put-sin-token-401.png) | Sin cabecera `Authorization`: `HTTP/1.1 401 Unauthorized` con `WWW-Authenticate: Bearer`. |
| [p4-put-agente-403.png](docs/evidencia/p4-put-agente-403.png) | Con el token de `agente@soporte.local`: `HTTP/1.1 403 Forbidden`. |
| [p4-put-supervisor-204.png](docs/evidencia/p4-put-supervisor-204.png) | Con el token de `supervisor@soporte.local`: `HTTP/1.1 204 No Content`. |
| [p4-put-admin-204.png](docs/evidencia/p4-put-admin-204.png) | Con el token de `admin@soporte.local`: `HTTP/1.1 204 No Content`. |

## Uso de herramientas de apoyo

El desarrollo se apoyó en el modelo local Qwen3.6 35B vía llama.cpp, quedando las inline suggestions
de GitHub Copilot en Rider como complemento, de las que se corrigieron o descartaron varias que
estaban mal.
