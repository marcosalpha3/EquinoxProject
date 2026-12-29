# Equinox Project: Arquitetura e Funcionamento

Documentação técnica do projeto Equinox, uma aplicação de referência em .NET que implementa DDD, CQRS, Event Sourcing (parcial), injeção de dependência nativa e autenticação com ASP.NET Identity e JWT.

> Base da análise: código-fonte em `src/`, testes em `tests/` e configuração em `.github/workflows/`. Todos os `csproj` estão em **net9.0**.

---

## 1. Visão geral

O Equinox é composto por **duas aplicações web** que compartilham a mesma camada de domínio, aplicação e infraestrutura:

| Aplicação | Projeto | Tipo | Público |
|---|---|---|---|
| API REST | `Equinox.Services.Api` | ASP.NET Core Web API com JWT e Swagger | Clientes HTTP, SPAs, integrações |
| Interface web | `Equinox.UI.Web` | ASP.NET Core MVC com Razor Pages (Identity UI) | Usuários no navegador |

O domínio de exemplo é o **cadastro de clientes** (`Customer`), com nome, e-mail (único) e data de nascimento.

---

## 2. Arquitetura

### 2.1 Camadas e dependências

```mermaid
flowchart TB
    subgraph Apresentacao["Apresentação"]
        API["Equinox.Services.Api<br/>(Controllers REST)"]
        UI["Equinox.UI.Web<br/>(MVC + Razor Pages)"]
    end

    subgraph Aplicacao["Aplicação"]
        APP["Equinox.Application<br/>CustomerAppService, ViewModels,<br/>Extensions, CustomerHistory"]
    end

    subgraph Dominio["Domínio"]
        DOM["Equinox.Domain<br/>Customer, Commands, Validations,<br/>Events, Handlers, IRepository"]
        CORE["Equinox.Domain.Core<br/>IEventStore, StoredEvent"]
    end

    subgraph Infra["Infraestrutura"]
        DATA["Equinox.Infra.Data<br/>EF Core, Repositórios,<br/>SqlEventStore, Migrations"]
        BUS["Equinox.Infra.CrossCutting.Bus<br/>InMemoryBus"]
        ID["Equinox.Infra.CrossCutting.Identity<br/>Identity, JWT, Claims"]
        IOC["Equinox.Infra.CrossCutting.IoC<br/>NativeInjectorBootStrapper"]
    end

    API --> APP
    UI --> APP
    API --> ID
    UI --> ID
    APP --> DOM
    APP --> CORE
    DOM --> CORE
    DATA --> DOM
    DATA --> CORE
    BUS --> CORE
    BUS --> DOM
    IOC -.registra.-> APP
    IOC -.registra.-> DOM
    IOC -.registra.-> DATA
    IOC -.registra.-> BUS
```

**Regra principal:** o código do domínio (`Equinox.Domain` e `Equinox.Domain.Core`) não usa tipos de nenhuma outra camada. Isso é verificado por testes de arquitetura (ver seção 7). A infraestrutura implementa interfaces do domínio, como `ICustomerRepository` e `IEventStore`. **Exceção no projeto:** o `Equinox.Domain.csproj` referencia o `Equinox.Infra.CrossCutting.Bus`, que é infraestrutura, embora o código do domínio não o use. Os testes não acusam essa referência porque analisam os tipos usados, não o `.csproj`.

### 2.2 Estrutura dos projetos

#### `Equinox.Domain.Core`: núcleo compartilhado
- `Events/IEventStore.cs`: contrato para persistir eventos (`Save<T>(T theEvent)`).
- `Events/StoredEvent.cs`: registro persistido de um evento, com `AggregateId`, `MessageType`, `Data` (JSON), `User` e `Id`.

#### `Equinox.Domain`: regras de negócio
- `Models/Customer.cs`: agregado raiz (`IAggregateRoot`) com construtor, propriedades com `private set` e construtor protegido para o EF.
- `Commands/`: comandos de intenção (`RegisterNewCustomerCommand`, `UpdateCustomerCommand`, `RemoveCustomerCommand`), derivados de `CustomerCommand`, que herda de `Command` (NetDevPack).
- `Commands/Validations/`: regras FluentValidation aplicadas a cada comando.
- `Commands/CustomerCommandHandler.cs`: executa os casos de uso. Valida, verifica unicidade de e-mail, registra eventos de domínio e confirma a transação via `Commit`.
- `Events/`: eventos de domínio (`CustomerRegisteredEvent`, `CustomerUpdatedEvent`, `CustomerRemovedEvent`) e `CustomerEventHandler`, que hoje contém apenas comentários (`// Send some greetings e-mail`), servindo como ponto de extensão.
- `Interfaces/ICustomerRepository.cs`: contrato de persistência, com `UnitOfWork`.

#### `Equinox.Application`: orquestração
- `Services/CustomerAppService.cs`: fachada usada pelos controllers. Não contém regra de negócio. Converte ViewModels em comandos e envia pelo mediador.
- `Interfaces/ICustomerAppService.cs`: contrato da fachada.
- `ViewModels/CustomerViewModel.cs`: DTO com anotações de validação (`[Required]`, `[EmailAddress]`, `[MinLength]`, `[MaxLength]`), usado tanto na API quanto nas views.
- `Extensions/CustomerExtensions.cs`: mapeamento manual entre entidade, ViewModel e comandos (substitui o AutoMapper).
- `EventSourcedNormalizers/CustomerHistory.cs`: transforma os eventos armazenados em um histórico legível (ação, quem fez, quando e o que mudou).

#### `Equinox.Infra.Data`: persistência
- `Context/EquinoxContext.cs`: `DbContext` principal (tabela `Customers`). Implementa `IUnitOfWork` e o método `Commit()`, que publica os eventos de domínio antes de salvar.
- `Context/EventStoreSQLContext.cs`: `DbContext` separado para a tabela de eventos (`StoredEvent`).
- `Mappings/`: configurações EF (`CustomerMap`, `StoredEventMap`). Strings são mapeadas como `varchar(100)`.
- `Repository/CustomerRepository.cs`: implementa `ICustomerRepository`. `GetByEmail` usa `AsNoTracking`.
- `EventSourcing/SqlEventStore.cs`: implementa `IEventStore`. Serializa o evento em JSON (Newtonsoft) e grava com o usuário atual.
- `Repository/EventSourcing/EventStoreSQLRepository.cs`: lê e grava `StoredEvent` por `AggregateId`.
- `Migrations/`: migrations EF Core (SQLite).

#### `Equinox.Infra.CrossCutting.Bus`: mediador
- `InMemoryBus.cs`: implementa `IMediatorHandler`.
  - `SendCommand`: envia o comando ao handler correspondente.
  - `PublishEvent`: grava o evento no event store (exceto `DomainNotification`) e publica para os handlers de notificação.

#### `Equinox.Infra.CrossCutting.Identity`: autenticação e autorização
- `Configuration/AspNetIdentityConfig.cs`: configura Identity, JWT Bearer e banco de identidade.
  - API: `AddIdentityApiEndpoints` e JWT.
  - Web: `AddDefaultUI` e login social (Google e Facebook).
- `API/JwtBuilder.cs`: monta o token com claims do usuário, claims de roles e configurações de `AppSettings`.
- `Authorization/CustomAuthorizeAttribute.cs` e `CustomAuthorizationValidation.cs`: autorização baseada em claims (ex.: `Customers` com valor `Write`).
- `User/AspNetUser.cs`: expõe o usuário autenticado (`Name`, `GetUserEmail()`) para o `SqlEventStore` registrar quem fez cada alteração.
- `Data/EquinoxIdentityContext.cs`: contexto do ASP.NET Identity.

#### `Equinox.Infra.CrossCutting.IoC`: injeção de dependência
- `NativeInjectorBootStrapper.RegisterServices(builder)` registra todas as dependências, todas com ciclo de vida **Scoped**, exceto `IHttpContextAccessor` (Singleton).

#### `Equinox.Services.Api`: API REST
- `Program.cs`: monta o pipeline (HTTPS, CORS liberado para qualquer origem, autenticação, autorização, controllers, Identity API e Swagger).
- `Controllers/CustomerController.cs`, `AccountController.cs`, `ApiController.cs` (base com `CustomResponse`).
- `Configurations/`: configuração por partes (`ApiConfig`, `DatabaseConfig`, `SwaggerConfig`, `DependencyInjectionConfig`).

#### `Equinox.UI.Web`: interface MVC
- `Program.cs`: mesma estrutura de configuração da API, mais MVC, Razor Pages e seed de dados.
- `Controllers/CustomerController.cs`: CRUD de clientes com views Razor.
- `Controllers/HomeController.cs`: páginas `Index`, `About` e `Privacy`.
- `Areas/Identity/`: páginas de login, registro e logout (Identity UI).
- `Configurations/DbMigrationHelpers.cs`: aplica migrations e cria dados de exemplo em ambiente de desenvolvimento.
- `ViewComponents/SummaryViewComponent.cs`: componente de resumo.
- `wwwroot/`: CSS, JavaScript e bibliotecas (Bootstrap, jQuery, jQuery Validation).

### 2.3 Padrões aplicados

| Padrão | Onde aparece |
|---|---|
| **DDD**: agregado, entidade, repositório | `Customer`, `ICustomerRepository` |
| **CQRS** (comandos separados de consultas) | Comandos via `IMediatorHandler.SendCommand`. Consultas diretas no `CustomerAppService` |
| **Mediator** | `InMemoryBus` com `NetDevPack.SimpleMediator` |
| **Domain Events** | `AddDomainEvent` no agregado, publicado em `EquinoxContext.Commit()` |
| **Domain Notification** | `AddError` nos handlers, retornado como `ValidationResult` |
| **Unit of Work** | `EquinoxContext` implementa `IUnitOfWork` |
| **Event Sourcing (parcial)** | Cada evento é gravado em `StoredEvent`, mas o estado atual vem de tabelas tradicionais, e não da reprodução dos eventos |
| **Repository** | `CustomerRepository` e `EventStoreSqlRepository` |
| **Injeção de dependência** | `NativeInjectorBootStrapper` |
| **Primary constructor** (C# 12) | `CustomerCommandHandler`, `CustomerAppService`, `InMemoryBus`, `CustomerController` (UI) |

---

## 3. Fluxo de funcionamento

### 3.1 Escrita: cadastrar um cliente (`POST /customer`)

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente (HTTP)
    participant Ctl as CustomerController (API)
    participant App as CustomerAppService
    participant Med as InMemoryBus (IMediatorHandler)
    participant H as CustomerCommandHandler
    participant Repo as CustomerRepository
    participant Ctx as EquinoxContext
    participant ES as SqlEventStore
    participant NH as CustomerEventHandler

    C->>Ctl: POST /customer (JSON, JWT)
    Ctl->>Ctl: Valida ModelState e policy [CustomAuthorize("Customers","Write")]
    Ctl->>App: Register(CustomerViewModel)
    App->>App: ToRegisterCommand()
    App->>Med: SendCommand(RegisterNewCustomerCommand)
    Med->>H: Handle(command)
    H->>H: IsValid() (FluentValidation)
    H->>Repo: GetByEmail(email)
    alt E-mail já existe
        H-->>Ctl: ValidationResult com erro (400)
    else E-mail livre
        H->>H: new Customer(...) + AddDomainEvent(CustomerRegisteredEvent)
        H->>Repo: Add(customer)
        H->>Ctx: Commit()
        Ctx->>Med: PublishDomainEvents
        Med->>ES: Save(evento)  [grava StoredEvent]
        Med->>NH: Publish(CustomerRegisteredEvent)
        Ctx->>Ctx: SaveChangesAsync()
        H-->>Ctl: ValidationResult válido
    end
    Ctl-->>C: 200 OK ou 400 com lista de Messages
```

Passo a passo:

1. O controller recebe o JSON e a validação de atributos do ViewModel é executada.
2. A autorização verifica a claim `Customers` com valor `Write` no token.
3. `CustomerAppService` converte o ViewModel em `RegisterNewCustomerCommand` e envia pelo mediador.
4. O handler executa `IsValid()` com FluentValidation. Se houver erro, retorna sem tocar no banco.
5. O handler verifica se o e-mail já existe. Se existir, adiciona um erro de negócio.
6. O agregado `Customer` é criado com um `CustomerRegisteredEvent` em sua lista de eventos de domínio.
7. `Commit()` do `EquinoxContext` chama `PublishDomainEvents`:
   - Limpa os eventos do agregado.
   - Publica cada um pelo `InMemoryBus`, que grava no event store (`SqlEventStore.Save`) e notifica os handlers.
8. `SaveChangesAsync()` persiste o cliente no banco.
9. A resposta volta como `200 OK`, ou como `400 BadRequest` com `ValidationProblemDetails` contendo a chave `Messages`.

### 3.2 Escrita: atualizar e remover

- **`PUT /customer`** (`UpdateCustomerCommand`): mesmo fluxo. Antes de atualizar, verifica se o e-mail pertence a outro cliente. Gera `CustomerUpdatedEvent`.
- **`DELETE /customer?id=...`** (`RemoveCustomerCommand`): busca o cliente pelo ID. Se não existir, retorna "The customer doesn't exists.". Caso contrário, gera `CustomerRemovedEvent` e remove o registro.

### 3.3 Leitura

Leituras não passam pelo mediador:

- `GET /customer` e `GET /customer/{id}`: o `CustomerAppService` consulta o `ICustomerRepository` e converte para `CustomerViewModel`.
- `GET /customer/history/{id}`: o `CustomerAppService` lê os `StoredEvent` do agregado e passa para `CustomerHistory.ToJavaScriptCustomerHistory`. Esse método:
  1. Desserializa o JSON de cada evento.
  2. Define a ação (`Registered`, `Updated`, `Removed`) e o autor (`Who`).
  3. Ordena por data.
  4. Omite campos que não mudaram em relação ao registro anterior, deixando visível só o que foi alterado.

### 3.4 Autenticação (API)

```mermaid
sequenceDiagram
    participant C as Cliente
    participant Acc as AccountController
    participant Id as UserManager / SignInManager
    participant JWT as JwtBuilder

    C->>Acc: POST /account/new (email, senha)
    Acc->>Id: CreateAsync(user)
    Id-->>Acc: OK
    Acc->>JWT: BuildToken()
    JWT-->>C: Token JWT

    C->>Acc: POST /account/enter (email, senha)
    Acc->>Id: PasswordSignInAsync(lockoutOnFailure: true)
    alt Credenciais válidas
        Acc->>JWT: BuildToken() com claims e roles
        JWT-->>C: Token JWT
    else Bloqueado
        Acc-->>C: 400 "This user is temporarily blocked"
    else Inválido
        Acc-->>C: 400 "Incorrect user or password"
    end
```

O token é enviado depois em `Authorization: Bearer <token>`. O middleware `AddJwtBearer` valida a chave, o emissor (`Issuer`) e a audiência (`Audience`) definidos em `AppSettings`.

### 3.5 Interface web

O `CustomerController` da UI segue o mesmo caminho de escrita (`_customerAppService.Register/Update/Remove`), mas trabalha com Views Razor e `ViewBag.Sucesso` para mensagens de confirmação. A rota de histórico (`customer-management/customer-history/{id}`) devolve JSON para ser consumido pela tela de detalhes.

---

## 4. Modelo de dados

### 4.1 Banco principal (`EquinoxContext`)

Tabela `Customers`:

| Coluna | Tipo | Regras |
|---|---|---|
| `Id` | `uniqueidentifier` | Chave primária |
| `Name` | `varchar(100)` | Obrigatório, 2 a 100 caracteres na validação |
| `Email` | `varchar(100)` | Obrigatório, formato de e-mail, único na aplicação |
| `BirthDate` | `datetime` | Obrigatório |

### 4.2 Event store (`EventStoreSQLContext`)

Tabela `StoredEvent`:

| Coluna | Descrição |
|---|---|
| `Id` | Identificador do registro do evento |
| `AggregateId` | ID do cliente a que o evento pertence |
| `MessageType` | Nome do evento, ex.: `CustomerRegisteredEvent` |
| `Data` | JSON com o conteúdo do evento |
| `User` | Nome ou e-mail do usuário que disparou a ação |
| `Timestamp` | Momento da ocorrência (vem do próprio evento) |

### 4.3 Banco de identidade (`EquinoxIdentityContext`)

Tabelas padrão do ASP.NET Identity (`AspNetUsers`, `AspNetRoles`, `AspNetUserClaims`, etc.). As claims são usadas para autorização, por exemplo `Customers = Write,Remove`.

---

## 5. Configuração e execução

### 5.1 Requisitos
- .NET SDK 9.0.
- Visual Studio (recomendado) ou VS Code.

### 5.2 Configurações por ambiente

| Arquivo | Conteúdo principal |
|---|---|
| `appsettings.json` | Logging, `AllowedHosts`, `AppSettings` (JWT: `SecretKey`, `Issuer`, `Audience`, `Expiration`) |
| `appsettings.Development.json` | String de conexão `DefaultConnection` |
| `appsettings.Staging.json` / `Testing.json` | Ajustes por ambiente |

**Chaves JWT:** `AppSettings:SecretKey` deve ser forte e não deve ser versionada em produção. Use variáveis de ambiente ou um cofre de segredos.

**Login social (UI):** em `appsettings.Development.json` da UI, as chaves de Google e Facebook estão com `SetYourDataHere`. Preencha com as credenciais reais se quiser usar esse login.

### 5.3 Execução

1. Restaure os pacotes: `dotnet restore`.
2. Execute a API: `dotnet run --project src/Equinox.Services.Api`. Swagger UI disponível em `/swagger`.
3. Execute a UI: `dotnet run --project src/Equinox.UI.Web`.

Em **Development** (ou ambiente `Docker`), a UI aplica as migrations de todos os contextos e cria um usuário de teste e um cliente de exemplo (`DbMigrationHelpers.EnsureSeedData`). Não há seed em produção.

### 5.4 Docker

Há `Dockerfile` em `src/Equinox.Services.Api` e `src/Equinox.UI.Web`, e `.dockerignore` na raiz.

---

## 6. Endpoints

### 6.1 API (`Equinox.Services.Api`)

| Método | Rota | Autorização | Descrição |
|---|---|---|---|
| GET | `/customer` | Anônimo | Lista clientes |
| GET | `/customer/{id}` | Anônimo | Busca cliente |
| POST | `/customer` | `Customers:Write` | Cadastra cliente |
| PUT | `/customer` | `Customers:Write` | Atualiza cliente |
| DELETE | `/customer?id={id}` | `Customers:Remove` | Remove cliente |
| GET | `/customer/history/{id}` | Anônimo | Histórico de alterações |
| POST | `/account/new` | Anônimo | Cria usuário e retorna JWT |
| POST | `/account/enter` | Anônimo | Autentica e retorna JWT |
| * | `/register`, `/login`, etc. | Identity API | Endpoints padrão de `MapIdentityApi` |

Todos os endpoints de escrita exigem `Authorization: Bearer <token>`.

### 6.2 Interface web (`Equinox.UI.Web`)

| Rota | Descrição |
|---|---|
| `/` | Página inicial |
| `/Home/About` | Sobre |
| `/customer-management/list-all` | Lista de clientes |
| `/customer-management/customer-details/{id}` | Detalhes |
| `/customer-management/register-new` | Cadastro (requer `Customers:Write`) |
| `/customer-management/edit-customer/{id}` | Edição (requer `Customers:Write`) |
| `/customer-management/remove-customer/{id}` | Exclusão (requer `Customers:Remove`) |
| `/customer-management/customer-history/{id}` | Histórico em JSON |
| `/Identity/Account/Login`, `/Register`, `/Logout` | Autenticação |

---

## 7. Testes e qualidade

- **`tests/Equinox.Tests.Architecture`**: testes de arquitetura com NetArchTest.Rules. Verificam regras como:
  - O código do domínio não usa tipos de outras camadas (referências no `.csproj` não são verificadas).
  - Classes base são abstratas.
  - Interfaces começam com `I`.
  - Repositórios têm construtor com parâmetros.
  - A aplicação web não depende diretamente de dados.
- **CI** (`.github/workflows/dotnet-core.yml`): em todo push e pull request para `master`, executa `dotnet restore`, `dotnet build --configuration Release` e `dotnet test`.

---

## 8. Pontos de atenção encontrados na análise

Estes itens não impedem a execução, mas merecem revisão:

1. **Inconsistência de banco na API.** `Equinox.Services.Api/Configurations/DatabaseConfig.cs` sempre usa `UseSqlServer`, enquanto a identidade usa SQLite em Development e as migrations são SQLite. O `appsettings.Development.json` da API aponta para LocalDB. Para rodar a API localmente, confirme qual banco está ativo.
2. **Consistência entre event store e banco principal.** Em `EquinoxContext.Commit()`, os eventos são gravados no event store antes do `SaveChangesAsync()` do banco principal, e os dois contextos não compartilham transação. Se o `SaveChanges` falhar, o histórico pode registrar uma alteração que não ocorreu.
3. **Estado estático em `CustomerHistory`.** A propriedade `HistoryData` é `static` e mutável. Em requisições concorrentes, isso pode misturar históricos de clientes diferentes. Uma correção simples é trocar por variável local.
4. **Unicidade de e-mail só na aplicação.** A verificação é feita por `GetByEmail` antes do insert. Sem índice único no banco, duas requisições simultâneas podem cadastrar o mesmo e-mail.
5. **Segredo JWT versionado.** `appsettings.Development.json` contém `SecretKey`. Mover para segredos de usuário ou variáveis de ambiente.
6. **Eventos sem efeito.** `CustomerEventHandler` está vazio. É o ponto para e-mails de boas-vindas, notificações etc.
7. **Versão de framework.** O código está em .NET 9. O commit mais recente (`6b54237`) atualizou textos do site para ".NET 10", mas os `csproj` ainda são `net9.0`. Verifique se a menção está correta.
8. **CORS aberto.** A API aceita qualquer origem, cabeçalho e método (`AllowAnyOrigin`). Restrinja em produção.
9. **Login de teste em seed.** A UI cria um usuário `teste@teste.com` com claims de escrita e remoção em Development. Não deve existir em ambientes reais.

---

## 9. Glossário

- **Agregado (Aggregate Root)**: entidade que garante a consistência de um conjunto de objetos. Aqui, `Customer`.
- **Command**: intenção de mudar o estado do sistema (ex.: `RegisterNewCustomerCommand`).
- **Domain Event**: fato ocorrido no domínio (ex.: `CustomerRegisteredEvent`).
- **Domain Notification**: erros de negócio retornados ao chamador, em vez de exceções.
- **Event Store**: tabela que guarda os eventos em ordem, com quem fez e quando.
- **Mediator**: componente que encaminha comandos e eventos para seus handlers, sem acoplamento direto.
- **Unit of Work**: unidade que agrupa alterações e as confirma juntas (`SaveChanges`).
- **ViewModel**: objeto de transferência entre a interface (API ou views) e a aplicação.
