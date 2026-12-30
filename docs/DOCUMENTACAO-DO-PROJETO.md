# Equinox Project: arquitetura e funcionamento

O Equinox é uma aplicação de referência em .NET 10 que implementa um cadastro de clientes com DDD, CQRS, eventos de domínio e um histórico de alterações. O cadastro é simples de propósito: o interesse está na organização do código.

- **Parte 1, Arquitetura:** como o código está dividido e quem depende de quem.
- **Parte 2, Funcionamento:** o que acontece em cada operação e como executar.
- **Parte 3, Pontos de atenção:** problemas encontrados, com a evidência de cada um.

> Análise de 22/12/2026, na branch `feature/pagina-sobre`. O código foi lido, compilado e executado em uma cópia isolada. O que não foi testado em execução está indicado como "por leitura".

---

# Parte 1: Arquitetura

## 1.1 Visão geral

Há duas aplicações web independentes sobre o mesmo núcleo:

| Aplicação | Projeto | O que é | Autenticação |
|---|---|---|---|
| Site | `Equinox.UI.Web` | ASP.NET Core MVC + Razor Pages (Identity) | Cookie |
| API | `Equinox.Services.Api` | Web API REST + Swagger | JWT |

O site **não** chama a API. As duas usam a camada de aplicação diretamente, no próprio processo.

## 1.2 Projetos

| Camada | Projeto | Responsabilidade |
|---|---|---|
| Apresentação | `Equinox.UI.Web` | Telas, login, migrations e dados iniciais |
| Serviços | `Equinox.Services.Api` | Endpoints REST, emissão de JWT, Swagger |
| Aplicação | `Equinox.Application` | `CustomerAppService`, ViewModels, conversões, montagem do histórico |
| Domínio | `Equinox.Domain` | `Customer`, comandos, validações, handlers, eventos, `ICustomerRepository` |
| Domínio | `Equinox.Domain.Core` | `IEventStore` e `StoredEvent` |
| Infra | `Equinox.Infra.Data` | EF Core: contextos, repositórios, event store, migrations |
| Infra | `Equinox.Infra.CrossCutting.Bus` | `InMemoryBus`, o mediador |
| Infra | `Equinox.Infra.CrossCutting.Identity` | ASP.NET Identity, JWT, autorização por claims, usuário atual |
| Infra | `Equinox.Infra.CrossCutting.IoC` | Registro das dependências |
| Testes | `Equinox.Tests.Architecture` | Regras de arquitetura com NetArchTest |

## 1.3 Dependências reais

O diagrama vem dos `ProjectReference` dos `.csproj`. A seta significa "referencia".

```mermaid
flowchart TB
    UI["UI.Web"]
    API["Services.Api"]
    IOC["CrossCutting.IoC"]
    APP["Application"]
    DATA["Infra.Data"]
    ID["CrossCutting.Identity"]
    DOM["Domain"]
    BUS["CrossCutting.Bus"]
    CORE["Domain.Core"]

    UI --> APP
    UI --> ID
    UI --> IOC
    API --> APP
    API --> ID
    API --> IOC
    API --> BUS
    IOC --> APP
    IOC --> DATA
    IOC --> DOM
    APP --> DOM
    APP --> DATA
    DATA --> DOM
    DATA --> ID
    ID --> DOM
    DOM --> CORE
    DOM --> BUS
    BUS --> CORE
```

A inversão de dependência é respeitada no essencial: o domínio define `ICustomerRepository` e `IEventStore`, e `Infra.Data` os implementa. Há dois desvios em relação ao DDD em camadas clássico:

- **`Domain` referencia `CrossCutting.Bus`** (`Equinox.Domain.csproj:8`). Nenhuma classe do domínio usa o projeto, então a referência existe só no `.csproj`.
- **`Application` referencia `Infra.Data`** (`CustomerAppService.cs:10`), porque `IEventStoreRepository` está na infraestrutura, e não no domínio.

O teste "Domain Should Not Have Any Dependencies" passa mesmo com o primeiro desvio: ele verifica os tipos usados no código, não as referências de projeto.

## 1.4 Padrões aplicados

| Padrão | Onde está | Observação |
|---|---|---|
| Aggregate Root | `Customer` | Setters privados. A entidade só guarda dados: as regras ficam nas validações e no handler |
| CQRS | Escrita por comandos, leitura direto no repositório | Separação só no código: mesmo banco e mesmo modelo |
| Mediator | `InMemoryBus` sobre `NetDevPack.SimpleMediator` | Em memória e síncrono, sem fila |
| Domain Events | `customer.AddDomainEvent(...)`, publicados em `EquinoxContext.Commit()` | `CustomerEventHandler` está vazio, é um ponto de extensão |
| Event Store | Tabela `StoredEvent` | É **auditoria**, não Event Sourcing completo: o estado vem da tabela `Customers`, nunca da reprodução dos eventos |
| Unit of Work | `EquinoxContext.Commit()` | |
| Repository | `CustomerRepository`, `EventStoreSqlRepository` | |
| Erros sem exceção | `AddError(...)` retorna `ValidationResult` | O controller converte em HTTP 400 ou em mensagem na tela |

## 1.5 Injeção de dependência

`NativeInjectorBootStrapper.RegisterServices` registra mediador, serviço de aplicação, handlers, repositórios e contextos, todos como **Scoped** (uma instância por requisição). O usuário atual (`IAspNetUser`, Scoped) e o `IHttpContextAccessor` (Singleton) são registrados em `AspNetIdentityConfig`.

Os handlers são registrados um a um. **Um comando ou evento novo precisa ser incluído nesse arquivo**, ou o mediador não o encontra.

## 1.6 Dados

Três contextos do EF Core usam a mesma connection string, `DefaultConnection`:

| Contexto | Tabelas |
|---|---|
| `EquinoxContext` | `Customers` |
| `EventStoreSqlContext` | `StoredEvent` |
| `EquinoxIdentityContext` | `AspNetUsers`, `AspNetUserClaims` e demais tabelas do Identity |

**`Customers`**: `Id` (PK), `Name` varchar(100), `Email` varchar(100), `BirthDate`. Todas obrigatórias. Não há índice único em `Email`.

**`StoredEvent`**

| Coluna | Propriedade | Conteúdo |
|---|---|---|
| `Id` | `Id` | Identificador do registro |
| `AggregateId` | `AggregateId` | Id do cliente |
| `Action` | `MessageType` | Ex.: `CustomerRegisteredEvent` |
| `CreationDate` | `Timestamp` | Momento em que o registro foi criado |
| `Data` | `Data` | Evento completo em JSON |
| `User` | `User` | Quem fez a alteração |

**Banco por ambiente**

| Aplicação | Development | Outros ambientes |
|---|---|---|
| Site | SQLite (`EquinoxProject.db`) | SQL Server |
| API: clientes e eventos | SQL Server | SQL Server |
| API: usuários | SQLite | SQL Server |

A API em Development mistura dois bancos com uma única connection string e não funciona por completo (item 4 da Parte 3).

As migrations são de SQLite. Para SQL Server existe o script `sql/GenerateDataBase.sql`, que cria o banco `Equinox` com todas as tabelas.

## 1.7 Tecnologias

.NET 10, ASP.NET Core, EF Core 10.0.16, ASP.NET Core Identity, NetDevPack 8.0.2, FluentValidation 11.11, Swashbuckle 8.1, Newtonsoft.Json 13, Bootstrap 4.3.1, jQuery 3.5.1, xUnit 2.9 e NetArchTest 1.3.

---

# Parte 2: Funcionamento

## 2.1 Escrita: cadastrar um cliente

```mermaid
sequenceDiagram
    autonumber
    participant C as Controller
    participant A as CustomerAppService
    participant B as InMemoryBus
    participant H as CustomerCommandHandler
    participant X as EquinoxContext
    participant E as SqlEventStore

    C->>C: Autoriza (claim) e valida o ViewModel
    C->>A: Register(viewModel)
    A->>B: SendCommand(RegisterNewCustomerCommand)
    B->>H: Handle(command)
    H->>H: IsValid() com FluentValidation
    H->>X: GetByEmail (via repositório)
    alt Dados inválidos ou e-mail em uso
        H-->>C: ValidationResult com erros
    else Tudo certo
        H->>H: new Customer + AddDomainEvent
        H->>X: Add e Commit()
        X->>B: PublishEvent(CustomerRegisteredEvent)
        B->>E: Save (grava em StoredEvent)
        B->>B: Publish para CustomerEventHandler
        X->>X: SaveChangesAsync (grava em Customers)
        H-->>C: ValidationResult sem erros
    end
```

O evento é gravado **antes** do cliente e em outra transação. Isso causa o item 2 da Parte 3.

**Edição e exclusão** seguem o mesmo caminho:

- **Editar:** recusa o e-mail se ele for de outro cliente. Não verifica se o cliente existe.
- **Excluir:** busca o cliente e devolve `The customer doesn't exists.` se não encontrar. A exclusão é física, mas o histórico permanece.

## 2.2 Regras de negócio

| Regra | Onde |
|---|---|
| Nome obrigatório, mínimo de 2 caracteres | ViewModel e comando |
| Nome com no máximo 100 caracteres | ViewModel (o comando aceita 150) |
| E-mail obrigatório e em formato válido | ViewModel e comando |
| **Cliente com 18 anos ou mais** | Comando |
| E-mail único | Handler |
| Id preenchido, na edição e na exclusão | Comando |

## 2.3 Leitura e histórico

Listagem e detalhes vão do `CustomerAppService` ao repositório, sem passar pelo mediador.

O histórico lê os eventos do cliente em `StoredEvent`, e `CustomerHistory` os transforma em linhas com ação, data, autor e **somente os campos que mudaram** em relação à linha anterior. No site, ele abre em uma janela na listagem, pelo botão com ícone de relógio.

## 2.4 Autenticação e autorização

As permissões são claims do tipo `Customers`, com os valores `Write` (cadastrar e editar) e `Remove` (excluir), separados por vírgula. O atributo `[CustomAuthorize("Customers", "Write")]` faz a verificação. Listar, ver detalhes e consultar o histórico são públicos.

| Situação | Site | API |
|---|---|---|
| Sem login | Redireciona para o login | 401 |
| Logado, sem a permissão | 403 | 403 |

**As contas novas são diferentes em cada aplicação:**

- Criada **no site**: recebe `Customers: Write` automaticamente (`Register.cshtml.cs:75`).
- Criada **na API** (`/account/new`): não recebe nenhuma claim, e toda escrita devolve 403 até que alguém insira a claim em `AspNetUserClaims`. Não há tela nem endpoint para isso.

O JWT leva `sub`, `email`, `jti`, `nbf`, `iat`, as claims e os roles do usuário. Ele vale 2 horas (`AppSettings:Expiration`).

## 2.5 Rotas do site

| Rota | Acesso |
|---|---|
| `/` e `/sobre` | Público |
| `/customer-management/list-all` | Público |
| `/customer-management/customer-details/{id}` | Público |
| `/customer-management/customer-history/{id}` | Público (JSON) |
| `/customer-management/register-new` | `Write` |
| `/customer-management/edit-customer/{id}` | `Write` |
| `/customer-management/remove-customer/{id}` | `Remove` |
| `/Identity/Account/Login`, `/Register`, `/Logout` | Público |
| `/error/{código}` | Público (403, 404 e 500) |

Todos os formulários exigem token antifalsificação (`AutoValidateAntiforgeryToken`).

## 2.6 Endpoints da API

| Método e rota | Acesso | Sucesso |
|---|---|---|
| `GET /customer` | Público | 200 |
| `GET /customer/{id}` | Público | 200, ou 204 se não existir |
| `GET /customer/history/{id}` | Público | 200 |
| `POST /customer` | `Write` | 204 |
| `PUT /customer` | `Write` | 204 (por leitura) |
| `DELETE /customer?id={id}` | `Remove` | 204 |
| `POST /account/new` | Público | 200 com o JWT |
| `POST /account/enter` | Público | 200 com o JWT |

- Erros de validação e de negócio devolvem 400 com `ValidationProblemDetails`. Os erros de negócio ficam na chave `Messages`.
- O login da API bloqueia a conta temporariamente após várias tentativas erradas. O do site não (`lockoutOnFailure: false`).
- `MapIdentityApi` também publica `/register`, `/login`, `/refresh` e outros, ocultos no Swagger. O token de `/login` tem outro formato, que não é JWT. Para usar os endpoints de clientes, obtenha o token em `/account/enter`.

## 2.7 Como executar

**Site** (só precisa do SDK do .NET 10):

```bash
dotnet run --project src/Equinox.UI.Web
```

Abra `https://localhost:61666`. Na primeira execução em Development, o site cria o banco SQLite, um cliente de exemplo e o usuário `teste@teste.com`, com senha `Teste@123` e permissão total.

**API** (precisa de SQL Server ou LocalDB):

1. Execute `sql/GenerateDataBase.sql` no servidor. O script cria um banco chamado `Equinox`.
2. Inicie em **Staging**, pois em Development o login falha:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Staging"
dotnet run --project src/Equinox.Services.Api --no-launch-profile -- --urls "https://localhost:5001"
```

3. Abra `https://localhost:5001/swagger`.

O script e o ambiente Staging foram testados em conjunto, com LocalDB e `TrustServerCertificate=True` na connection string. O comando acima, com HTTPS, não foi executado exatamente dessa forma.

**Testes:**

```bash
dotnet test
```

São 7 testes, todos de arquitetura, e todos passam. **Não há testes de regra de negócio, de API ou de tela.** O CI (`.github/workflows/dotnet-core.yml`) compila e testa em push e pull request para `master`.

## 2.8 Como adicionar uma operação

1. Crie o comando e a validação em `Domain/Commands`, e o evento em `Domain/Events`.
2. Implemente `IRequestHandler<SeuComando, ValidationResult>` no handler.
3. Registre o comando e o evento em `NativeInjectorBootStrapper`.
4. Exponha o método em `ICustomerAppService` e nos controllers.
5. Inclua o nome do evento no `switch` de `CustomerHistory`, ou ele aparecerá como `Unrecognized`.

---

# Parte 3: Pontos de atenção

## Corrigir primeiro

**1. XSS armazenado no histórico.** `Views/Customer/Index.cshtml:121` concatena nome e e-mail em HTML sem escapar, e a linha 128 insere o resultado na página. Um cliente chamado `<img src=x onerror=alert(1)>` foi aceito e voltou intacto no JSON. Como toda conta criada no site pode cadastrar clientes, qualquer visitante consegue plantar um script. *Cadastro e retorno confirmados. A execução no navegador é por leitura.*

**2. O histórico registra alterações que não aconteceram.** O evento é salvo antes do cliente, em outra transação (`EquinoxContext.cs:49-53`). Ao editar um id inexistente, a resposta foi erro 500 (`DbUpdateConcurrencyException`), mas o evento "Updated" ficou gravado. *Confirmado.*

**3. Históricos se misturam sob concorrência.** `CustomerHistory.HistoryData` é estático e compartilhado entre requisições (`CustomerHistory.cs:11`). Em 1000 consultas simultâneas a dois clientes, 166 voltaram com a quantidade errada de registros. Uma variável local resolve. *Confirmado.*

## Execução e ambientes

**4. O login da API falha em Development.** `AspNetIdentityConfig.cs:46` usa SQLite, mas a connection string é de SQL Server: `Connection string keyword 'server' is not supported`. `POST /account/new` devolve 500. *Confirmado.*

**5. As duas aplicações falham em Production com a configuração do repositório.** A API nem inicia, porque falta `AppSettings` (`NullReferenceException` em `AspNetIdentityConfig.cs:85`). O site inicia, mas a página inicial responde 500, porque faltam as chaves do Facebook. Também não há connection string para esse ambiente. *Confirmado.*

**6. O Dockerfile do site não acompanha o projeto.** Copia de `Equinox.UI.Web/`, sem o prefixo `src/`. As imagens dos dois Dockerfiles já são do .NET 10, mas a compilação delas não foi testada. *Por leitura.*

**7. O histórico pode sair fora de ordem.** A ordenação usa a data em texto, com precisão de segundos (`CustomerHistory.cs:18` e `54`), e a consulta não tem `ORDER BY`. No SQL Server, uma exclusão apareceu antes do cadastro feito no mesmo segundo. *Confirmado.*

## Segurança e dados

**8. Pacotes com vulnerabilidades conhecidas.** O build alerta sobre `Microsoft.Bcl.Cryptography` 10.0.2 (gravidade alta), que vem do SqlClient e do JwtBearer, e sobre `NuGet.Packaging` e `NuGet.Protocol` 6.12.1 (baixa), que vêm do `Microsoft.VisualStudio.Web.CodeGeneration.Design`. *Confirmado.*

**9. A chave do JWT está no repositório**, nos `appsettings` de Development, Staging e Testing. Em ambientes reais, use variáveis de ambiente ou um cofre de segredos.

**10. CORS liberado** para qualquer origem na API (`Program.cs`).

**11. E-mail único só no código.** Sem índice único no banco, dois cadastros simultâneos podem gravar o mesmo e-mail. *Por leitura.*

**12. `EquinoxProject.db` não está no `.gitignore`.** O arquivo contém usuários locais e pode ir para um commit por engano.

## Consistência

**13. Versão anunciada no site.** Resolvido: o site anuncia .NET 10 e EF Core 10, e os projetos usam essas versões.

**14. Limites de nome diferentes:** 150 no comando, 100 no ViewModel e no banco.

**15. Sobras no código:** `ApplicationDbContext` não é usado, e `Views/Home/Privacy.cshtml` não tem rota (404).

**16. `docs/index.md` está desatualizado:** ainda cita .NET Core 3.1, AutoMapper e MediatR.
