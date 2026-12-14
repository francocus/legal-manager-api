# LegalManager — API REST (.NET 10)

> **Trabajo Integrador Final (TIF)**  
> **Institución:** Universidad Tecnológica Nacional — Facultad Regional Rosario (UTN FRR)  
> **Carrera:** Tecnicatura Universitaria en Programación (TUP)  
> **Año Académico:** 2026  
>
> **Equipo de Desarrollo:**  
> - **Agustín Angelini**  
> - **Franco Cuscianna**  
> - **Thiago Cuscianna**  
>
> **Tutor del Proyecto:**  
> - **Matías Kraier**  
>
> 🌐 **Despliegue en la Nube (Microsoft Azure):**  
> - **API REST (Punto de acceso público):** [https://legalmanager-api-f4gqhqfsejdshrcm.chilecentral-01.azurewebsites.net](https://legalmanager-api-f4gqhqfsejdshrcm.chilecentral-01.azurewebsites.net)  
> - **Cliente Web (Frontend SPA):** [https://www.legalmanager.tech](https://www.legalmanager.tech)  
> - **Repositorio del Frontend:** [francocus/legal-manager-client](https://github.com/francocus/legal-manager-client)

---

## 1. Descripción y Función Principal

**LegalManager** es una solución de software compuesta por una API REST y una aplicación cliente web, concebida para la gestión operativa y administrativa integral de estudios jurídicos. A diferencia de los sistemas genéricos orientados únicamente al abogado, **LegalManager** incorpora un portal directo para que cada **cliente** consulte en tiempo real el estado de sus expedientes, descargue constancias o resúmenes aprobados y coordine turnos sin fricciones.

1. **Gestión de Expedientes (Causas Legales):** Registro y seguimiento de causas con soporte multi-área y multi-abogado, trazabilidad de actuaciones, validación temporal (`LastUpdate` ≥ `StartDate`) y control de ciclo de vida (`Activo`, `Pendiente`, `Cerrado`).
2. **Agenda y Turnos Profesionales:** Coordinación interactiva de citas (con expediente asociado o de primera consulta) con validación de disponibilidad horaria en tiempo real, detección de solapamientos a nivel de base de datos y cálculo automático del estado efectivo (`Finalizado`).
3. **Gestión Documental y Resúmenes con Inteligencia Artificial:** 
   - Subida y almacenamiento seguro de archivos PDF vinculados a cada causa (en Azure Blob Storage o en el sistema de archivos local).
   - Generación de constancias oficiales formateadas profesionalmente con **QuestPDF**.
   - Redacción asistida de resúmenes ejecutivos mediante **modelos de lenguaje (LLM)** a través de una arquitectura asincrónica y resiliente con **Polly**, bajo flujo de revisión y aprobación previa antes de su exposición al cliente.

---

## 2. Minuta de Relevamiento

### Roles de Usuario y Matriz de Permisos
El sistema implementa autenticación basada en **JSON Web Tokens (JWT)** con autorización por roles:

- **Administrador (Admin):** Propietario o director del estudio. Gestiona usuarios, asigna roles, audita todos los expedientes y administra la papelera global y el reseteo de demo.
- **Abogado (Lawyer):** Profesional a cargo de causas. Gestiona sus expedientes asignados, adjunta y aprueba documentos, coordina su agenda, configura sus días/horarios y genera resúmenes con IA.
- **Cliente (Client):** Usuario final que consulta el avance de sus causas propias, descarga documentación aprobada/pública y solicita o cancela sus turnos de atención.

| Funcionalidad / Módulo | Administrador | Abogado | Cliente |
|---|:---:|:---:|:---:|
| **Administración de Usuarios y Roles** | ✅ Sí | ❌ No | ❌ No |
| **Autorregistro inicial (contacto opcional)** | ❌ No | ❌ No | ✅ Sí (público) |
| **Edición controlada de perfil propio** | ✅ Sí | ✅ Sí (teléfono, especialidades) | ✅ Sí (teléfono, dirección) |
| **Creación de Expedientes** | ✅ Sí | ✅ Sí | ❌ No |
| **Gestión de Abogados en Causa** | ✅ Sí | ✅ Sí (asignados) | ❌ No |
| **Cambio de Estado de Causa** | ✅ Sí | ✅ Sí (asignados) | ❌ No |
| **Consulta de Expedientes** | ✅ Todos | 👁️ Solo asignados | 👁️ Solo propios |
| **Solicitud de Turnos** | ✅ Sí | ✅ De sus clientes | ✅ Solo propios |
| **Gestión de Agenda (Confirmar/Cancelar)** | ✅ Sí | ✅ Su agenda | 👁️ Solo cancelar propio |
| **Subida y Descarga de Documentos PDF** | ✅ Sí | ✅ De sus expedientes | 👁️ Descarga de propios |
| **Generación de Resumen IA y Constancias** | ✅ Sí | ✅ Sí (abiertos y cerrados) | ❌ No |
| **Configuración de Agenda y Horarios Libres** | ❌ No | ✅ Sí (propia) | ❌ No |
| **Papelera de Reciclaje y Restauración** | ✅ Sí (Total) | ✅ Sí (sus expedientes y turnos) | ❌ No |

### Reglas de Negocio
- **Baja Lógica Universal y Papelera:** Ninguna entidad se elimina de forma física en base de datos; todas implementan la propiedad `Active = false` para auditoría y consistencia histórica. Tanto administradores como abogados (para sus expedientes y turnos asignados) disponen del módulo de Papelera de Reciclaje (`TrashController`) para auditar con fecha y hora exacta (`datetime2`) y restaurar registros dados de baja.
- **Unicidad de Identificadores:** El DNI (con normalización de formato argentino), Email y Número de Expediente son estrictamente únicos.
- **Catálogo Cerrado de Especialidades / Áreas Legales:** Tanto los perfiles de abogados como los expedientes operan sobre un catálogo cerrado (`Civil`, `Comercial`, `Penal`, `Laboral`, `Familia`) con soporte **multi-especialidad**, garantizando consistencia en búsquedas y asignaciones.
- **Integridad de Expedientes:** Toda causa debe contar con un cliente titular, al menos un abogado responsable (no es posible desvincular al último abogado) y una fecha de última actualización (`LastUpdate`) igual o posterior a su fecha de inicio (`StartDate`).
- **Congelamiento y Retención de Casos Cerrados:** Un expediente en estado `Cerrado` no admite modificaciones, reaperturas ni la adición de nuevos documentos adjuntos. Conserva la generación y consulta de resúmenes asistidos con Inteligencia Artificial con fines de lectura, análisis y archivo histórico.
- **Agenda y Disponibilidad Flexible:** Los abogados configuran de manera autónoma los días de la semana y las franjas horarias personalizadas en las que atienden clientes (`PATCH /api/user/lawyer/{id}/schedule`). La API calcula la disponibilidad en tiempo real cruzando la agenda configurada con los turnos ya otorgados, aplicando doble protección contra doble reserva (validación lógica y constraint única filtrada `UX_Appointments_Lawyer_Slot`).
- **Seguridad en Cuentas:** Tokens de confirmación de email (24 h) y recuperación de contraseña (1 h) protegidos mediante hash SHA-256 de un solo uso. Revocación inmediata en `OnTokenValidated` para usuarios inactivos o no confirmados.

---

## 3. Diagrama de Clases

<div align="center">
  <img src="./docs/diagrama-clases.png" alt="Diagrama de Clases Conceptual" width="650" />
</div>

---

## 4. Arquitectura y Diseño del Sistema

### A. Patrón Clean Architecture
El sistema está construido en 4 proyectos desacoplados con flujo unidireccional de dependencias hacia el núcleo del dominio:

```
┌────────────────────────────────────────────────────────┐
│                     Presentation                       │
│   (Controllers, Auth Policies, Middlewares, DI Setup)  │
└───────────────────────────┬────────────────────────────┘
                            │
┌───────────────────────────▼────────────────────────────┐
│                      Application                       │
│   (Use Cases, Services, DTOs, Service Interfaces)      │
└─────────────┬────────────────────────────┬─────────────┘
              │                            │
┌─────────────▼─────────────┐ ┌────────────▼─────────────┐
│           Domain          │ │      Infrastructure      │
│ (Entities, Enums, Rules,  │ │ (EF Core, TPC, Repos,    │
│  Value Objects, Ports)    │ │  Blob Storage, AI Polly) │
└───────────────────────────┘ └──────────────────────────┘
```

- **`LegalManager.Domain`:** Núcleo sin dependencias de frameworks externos. Contiene entidades con lógica de negocio encapsulada (`Entities/`), enums (`Enums/`), constantes y reglas como `LegalAreas`, `FieldLengths` y `DniFormat` (`Constants/`, `ValueObjects/`), excepciones de dominio (`Exceptions/`) e interfaces de abstracción (`Interfaces/`).
- **`LegalManager.Application`:** Orquesta los casos de uso organizada por módulos funcionales (`Auth/`, `Users/`, `Cases/`, `Appointments/`, `Documents/`). Cada módulo cuenta con contratos de servicio (`Interfaces/`), implementaciones (`Services/`), DTOs (`DTOs/`) y validaciones transversales (`Common/`).
- **`LegalManager.Infrastructure`:** Implementaciones técnicas concretas: acceso a datos con EF Core (`Persistence/`), repositorios (`Repositories/`), autenticación y seguridad con JWT y BCrypt (`Auth/`), cliente de IA externa (`AI/`), generación de PDF con QuestPDF (`Pdf/`), almacenamiento de archivos (`Storage/`) y servicio de correo SMTP con MailKit (`Email/`).
- **`LegalManager.Presentation`:** Punto de entrada de la Web API. Aloja los controladores REST (`Controllers/`), middlewares de captura de excepciones y ProblemDetails (`Middleware/`), políticas de autorización (`Auth/`) y la configuración del contenedor de dependencias (`Program.cs`).

---

### B. Persistencia Relacional y Migraciones con EF Core (Code-First)
- **Base de Datos:** Microsoft SQL Server (Azure SQL Database en producción).
- **Mapeo de Herencia TPC (Table-Per-Concrete-Type):** La jerarquía polimórfica de `User` se persiste utilizando la estrategia TPC, generando tablas independientes para cada tipo concreto (`Clients`, `Lawyers`, `Admins`), optimizando consultas y evitando columnas nulas innecesarias.
- **Relaciones Complejas:** Relación muchos a muchos $N:M$ entre `Case` y `Lawyer` modelada mediante tabla intermedia `CaseLawyer`.
- **Migraciones y Snapshots:** Historial de migraciones versionado con EF Core CLI. La columna `LastUpdate` en `Cases` se persiste en formato `datetime2` y se actualiza de manera reactiva ante la carga o generación de nuevos documentos.
- **Resiliencia de Conexión:** Configuración de `EnableRetryOnFailure` en `Program.cs` para tolerar pausas automáticas de Azure SQL Serverless.

---

### C. Patrón Generic Repository y Repositorios Especializados
- **Interfaz Genérica:** `IRepository<T>` en la capa de Dominio (`where T : class, IEntity`), definiendo los métodos base: `Add`, `Update`, `Delete`, `GetAllAsync`, `GetByIdAsync` y `SaveAsync`.
- **Implementación Genérica Base:** `GenericRepository<T>` en Infraestructura, encapsulando las operaciones contra `DbSet<T>` y aplicando automáticamente el filtrado por baja lógica (`Active == true`).
- **Registro en Contenedor (DI):** Registrado como tipo genérico abierto (`AddScoped(typeof(IRepository<>), typeof(GenericRepository<>))`).
- **Repositorios Específicos:** `UsersRepository`, `CasesRepository`, `AppointmentsRepository` y `DocumentsRepository` heredan de `GenericRepository<T>` incorporando consultas especializadas (búsquedas por email/DNI, validación de franjas horarias y control de concurrencia).

---

### D. Inyección de Dependencias y Servicios
Todos los controladores delegan la ejecución en servicios de aplicación inyectados a través de interfaces:

- `IUserService` $\rightarrow$ `UserService`
- `ICaseService` $\rightarrow$ `CaseService`
- `IAppointmentService` $\rightarrow$ `AppointmentService`
- `IDocumentService` $\rightarrow$ `DocumentService`
- `IAuthService` $\rightarrow$ `AuthService`
- `IPasswordHasher` $\rightarrow$ `BCryptPasswordHasher`
- `ITokenService` $\rightarrow$ `JwtTokenService`
- `IFileStorage` $\rightarrow$ `AzureBlobFileStorage` / `LocalFileSystemStorage`
- `IPdfDocumentRenderer` $\rightarrow$ `QuestPdfRenderer`
- `IAccountEmailService` $\rightarrow$ `SmtpAccountEmailService`
- `IAiSummaryService` $\rightarrow$ `OpenCodeAiSummaryService`

---

### E. Consumo de Servicios de Terceros con HttpClientFactory y Resiliencia
Para la generación de resúmenes de causas con Inteligencia Artificial, la API consume un servicio externo de inferencia LLM mediante `IHttpClientFactory` y políticas de resiliencia con **Polly**:
1. **Retry con Backoff Exponencial y Jitter:** 3 intentos ante caídas de red, códigos `5xx` o `429`.
2. **Circuit Breaker:** Corta el tráfico durante 30 segundos tras registrar 5 fallas consecutivas.
3. **Timeout por Intento:** 15 segundos por intento (`HttpClient.Timeout = Timeout.InfiniteTimeSpan`).
4. **Degradación Elegante:** Ante indisponibilidad, lanza `AiSummaryUnavailableException`, devolviendo `502 Bad Gateway` con mensaje claro sin dejar documentos corruptos.

---

### F. Autenticación y Autorización Funcional (JWT)
- **Controlador de Autenticación (`AuthController`):** Endpoints de login (`POST /api/auth/login`), registro (`POST /api/auth/register`), confirmación de correo y recuperación de contraseña, autenticando credenciales con BCrypt y emitiendo tokens JWT HMAC-SHA256.
- **Configuración de Seguridad:** La clave secreta (`Jwt:Key`) se inyecta mediante variables de entorno seguras en Azure App Service (o `dotnet user-secrets` en desarrollo local).
- **Validación Estricta y Políticas:** Validación de `Issuer`, `Audience`, firma y tiempo de vida (`ClockSkew: TimeSpan.Zero`), combinada con políticas declarativas (`AdminsOnly`, `AdminOrLawyer`, `AllRoles`) y validación de tenencia (*ownership*) por recurso.

---

### G. Integración y Despliegue Continuo (CI/CD en Azure)
- **Pipeline Automatizado en GitHub Actions:** Configurado en `.github/workflows/deploy.yml`.
- **Flujo de Ejecución:** Ante cada `push` en `master`:
  1. Configura .NET 10, restaura dependencias y compila en modo `Release`.
  2. Ejecuta migraciones de Entity Framework Core contra Azure SQL (con reintentos).
  3. Publica y despliega automáticamente hacia **Azure App Service**.

---

### H. Endpoints y Funcionalidades Destacadas

1. **Agenda y Disponibilidad Dinámica de Abogados:**
   - `PATCH /api/user/lawyer/{id}/schedule`: Configura días (`days`: `[1, 2, 3, 4, 5]`) y franjas horarias (`slots`: `["09:00", "10:30", ...]`).
   - `GET /api/appointment/availability?lawyerId={id}&date={yyyy-MM-dd}`: Retorna en tiempo real los horarios libres filtrando turnos ya reservados.
2. **Resúmenes con Inteligencia Artificial (Causas Abiertas y Cerradas):**
   - `POST /api/case/{id}/summary`: Sintetiza un resumen ejecutivo mediante LLM tanto en causas en trámite (`Activo`, `Pendiente`) como archivadas (`Cerrado`), generando un PDF sujeto a aprobación (`POST /api/document/{id}/approve`).
3. **Módulo de Papelera de Reciclaje y Reseteo Controlado:**
   - `GET /api/trash`: Audita registros dados de baja lógica (`Active == false`) discriminados por entidad (`users`, `clients`, `cases`, `appointments`, `documents`).
   - `POST /api/trash/{entityType}/{id}/restore`: Restaura de forma inmediata el registro.
   - `POST /api/trash/reset-and-seed`: Endpoint administrativo para reinicializar la base de datos con la seed completa del TIF.

---

## 5. Puesta en Marcha Local

### Requisitos
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [SQL Server](https://www.microsoft.com/sql-server) o LocalDB
- [Git](https://git-scm.com/)

### Instrucciones de Ejecución
1. **Clonar el proyecto:**
   ```bash
   git clone https://github.com/francocus/legal-manager-api.git
   cd legal-manager-api
   ```
2. **Restaurar dependencias y herramientas:**
   ```bash
   dotnet restore
   dotnet tool restore
   ```
3. **Configurar la clave de API del LLM (User Secrets):**
   ```bash
   dotnet user-secrets set "Llm:ApiKey" "tu_clave_aqui" --project LegalManager.Presentation
   ```
4. **Ejecutar migraciones de base de datos:**
   ```bash
   dotnet ef database update --project LegalManager.Infrastructure --startup-project LegalManager.Presentation
   ```
5. **Iniciar la aplicación:**
   ```bash
   dotnet run --project LegalManager.Presentation
   ```
   La API levantará en `http://localhost:5133`. Al arrancar, `DatabaseSeeder` inicializa automáticamente una seed integral pensada para demostrar todos los flujos y estados del sistema:

   | Rol | Nombre | Email | Contraseña | Detalle |
   |---|---|---|---|---|
   | **Administrador** | Admin Sistema | `admin@legalmanager.local` | `Admin123!` | Gestión global y papelera |
   | **Abogado 1** | Mateo Quiroga | `abogado@legalmanager.local` | `Abogado123!` | `Civil, Familia, Comercial` |
   | **Abogado 2** | Sofía Martínez | `sofia.martinez@legalmanager.local` | `Abogado123!` | `Laboral, Civil` |
   | **Abogado 3** | Martín López | `martin.lopez@legalmanager.local` | `Abogado123!` | `Penal, Comercial` |
   | **Cliente 1** | Agustín Angelini | `cliente@legalmanager.local` | `Cliente123!` | Perfil completo |
   | **Cliente 2** | Valentina Rossi | `valentina.rossi@legalmanager.local` | `Cliente123!` | Perfil completo |
   | **Cliente 3** | Lucas Fernández | `lucas.fernandez@legalmanager.local` | `Cliente123!` | Perfil incompleto (sin dirección) |
   | **En Papelera** | Diego Morales | `diego.morales@legalmanager.local` | `Cliente123!` | Baja lógica (para restaurar) |

   - **Expedientes (8):** `EXP-2026-001` a `EXP-2026-008`, cubriendo `Activo`, `Pendiente` y `Cerrado`, las 5 áreas legales (`Civil`, `Comercial`, `Penal`, `Laboral`, `Familia`), casos multi-área y multi-abogado, y 1 causa en papelera.
   - **Documentos (10 PDFs):** cubre los 5 `DocumentType` (`Escrito`, `Expediente`, `Contrato`, `Prueba`, `Generado`), un Resumen IA aprobado, un Resumen IA pendiente de revisión, una Constancia PDF y 1 borrador en papelera.
   - **Turnos (8):** cubre `Pendiente`, `Confirmado`, `Cancelado`, `Finalizado`, 1 turno de primera consulta sin expediente (`CaseId = null`) y 1 turno en papelera.

---

## 6. Proyección y Mejoras Futuras

Gracias a su arquitectura desacoplada (*Clean Architecture*), el núcleo de **LegalManager** permite escalar hacia personalizaciones por estudio jurídico, entre ellas:
- **Adaptación a medida por estudio:** Branding personalizado, flujos por jurisdicción (ej. integración de nomenclatura y seguimiento procesal provincial) y campos específicos por fuero.
- **Sincronización con calendarios externos:** Exportación `.ics` / feeds iCal compatibles con Google Calendar y Apple Calendar.
- **Notificaciones proactivas:** Recordatorios automáticos por correo electrónico y WhatsApp ante vencimientos procesales o turnos próximos.
- **Soporte ampliado de evidencia:** Carga y previsualización de imágenes (JPG/PNG) además de documentación PDF.

---

## 7. Colección de Pruebas Automatizadas (Postman)

El repositorio incluye una colección integral lista para ejecutar en:  
📂 [`docs/LegalManager API.postman_collection.json`](./docs/LegalManager%20API.postman_collection.json)

- **Total:** 64 peticiones y 107 aserciones automatizadas cubriendo autenticación, usuarios, agenda, expedientes, documentos PDF/IA y papelera de reciclaje.
