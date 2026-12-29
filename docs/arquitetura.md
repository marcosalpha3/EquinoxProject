# Arquitetura do Equinox

O Equinox é um cadastro de clientes com duas aplicações, um site MVC e uma API REST, que compartilham as mesmas camadas de aplicação, domínio e dados. Tudo é `net9.0`, como mostra o `TargetFramework` de cada `.csproj`.

## Projetos da solution

As camadas são as pastas de [Equinox.sln](../Equinox.sln).

| Projeto | Camada | O que faz |
|---|---|---|
| [Equinox.UI.Web](../src/Equinox.UI.Web/Equinox.UI.Web.csproj) | 1 - Presentation | Site MVC, com as páginas de login e registro |
| [Equinox.Services.Api](../src/Equinox.Services.Api/Equinox.Services.Api.csproj) | 2 - Services | API REST com JWT e Swagger |
| [Equinox.Application](../src/Equinox.Application/Equinox.Application.csproj) | 3 - Application | Converte ViewModels em comandos e atende as consultas |
| [Equinox.Domain](../src/Equinox.Domain/Equinox.Domain.csproj) | 4 - Domain | Entidade `Customer`, comandos, validações e eventos |
| [Equinox.Domain.Core](../src/Equinox.Domain.Core/Equinox.Domain.Core.csproj) | 4 - Domain | Contrato `IEventStore` e classe `StoredEvent` |
| [Equinox.Infra.Data](../src/Equinox.Infra.Data/Equinox.Infra.Data.csproj) | 5.1 - Data | EF Core: contextos, repositórios e migrations |
| [Equinox.Infra.CrossCutting.Bus](../src/Equinox.Infra.CrossCutting.Bus/Equinox.Infra.CrossCutting.Bus.csproj) | 5.2 - CrossCutting | Mediador em memória, que entrega comandos e eventos |
| [Equinox.Infra.CrossCutting.Identity](../src/Equinox.Infra.CrossCutting.Identity/Equinox.Infra.CrossCutting.Identity.csproj) | 5.2 - CrossCutting | Usuários, JWT e autorização por claim |
| [Equinox.Infra.CrossCutting.IoC](../src/Equinox.Infra.CrossCutting.IoC/Equinox.Infra.CrossCutting.IoC.csproj) | 5.2 - CrossCutting | Registro da injeção de dependência |
| [Equinox.Tests.Architecture](../tests/Equinox.Tests.Architecture/Equinox.Tests.Architecture.csproj) | 6 - Tests | Testes das regras entre camadas |

## Quem depende de quem

Cada seta é um `ProjectReference` do `.csproj` do projeto de origem (links na tabela acima). O projeto de testes referencia todos os outros e ficou fora do desenho.

```mermaid
flowchart TD
    Web[UI.Web] --> App[Application]
    Web --> Identity[CrossCutting.Identity]
    Web --> IoC[CrossCutting.IoC]
    Api[Services.Api] --> App
    Api --> Bus[CrossCutting.Bus]
    Api --> Identity
    Api --> IoC
    IoC --> App
    IoC --> Domain
    IoC --> Data[Infra.Data]
    App --> Domain
    App --> Data
    Data --> Domain
    Data --> Identity
    Identity --> Domain
    Domain --> Core[Domain.Core]
    Domain --> Bus
    Bus --> Core
```

Duas setas surpreendem:

- **Application depende de Infra.Data:** [CustomerAppService.cs](../src/Equinox.Application/Services/CustomerAppService.cs#L10) usa `IEventStoreRepository`, que fica em Infra.Data.
- **Domain depende de Bus, que é infraestrutura:** o [.csproj](../src/Equinox.Domain/Equinox.Domain.csproj#L8) referencia Bus e Domain.Core. O código do Domain não usa nenhum tipo desses dois projetos, e [DomainTests.cs](../tests/Equinox.Tests.Architecture/DomainTests.cs#L11) proíbe esse uso. A referência a Domain.Core, porém, é necessária: é por ela que chega o pacote [NetDevPack](../src/Equinox.Domain.Core/Equinox.Domain.Core.csproj#L7), base de [Customer](../src/Equinox.Domain/Models/Customer.cs#L2) e dos comandos.

## Pontos de entrada

As portas vêm do `launchSettings.json` e valem só para desenvolvimento local.

| | Site | API |
|---|---|---|
| Entrada | [Program.cs](../src/Equinox.UI.Web/Program.cs) | [Program.cs](../src/Equinox.Services.Api/Program.cs) |
| Comando | `dotnet run --project src/Equinox.UI.Web` | `dotnet run --project src/Equinox.Services.Api` |
| Perfil "Self Hosted" | https 61666, http 61093 ([launchSettings](../src/Equinox.UI.Web/Properties/launchSettings.json#L43)) | https 5001, http 5000 ([launchSettings](../src/Equinox.Services.Api/Properties/launchSettings.json#L44)) |
| IIS Express | https 44314, http 10262 | https 44389, http 59223 |
| Página inicial | `/` (`Home/Index`) | `/swagger` |
| Banco em Development | SQLite ([DatabaseConfig.cs](../src/Equinox.UI.Web/Configurations/DatabaseConfig.cs#L12)) | SQL Server para clientes e eventos ([DatabaseConfig.cs](../src/Equinox.Services.Api/Configurations/DatabaseConfig.cs#L12)), SQLite para usuários ([AspNetIdentityConfig.cs](../src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs#L42)) |
| Banco nos outros ambientes | SQL Server | SQL Server |
| Migrations ao subir | Sim, em Development e Docker, com dados de exemplo ([DbMigrationHelpers.cs](../src/Equinox.UI.Web/Configurations/DbMigrationHelpers.cs#L30)) | Não |

## Fluxo do site

Cadastro de um cliente, do formulário ao banco:

1. O formulário envia `POST /customer-management/register-new` para [CustomerController.Create](../src/Equinox.UI.Web/Controllers/CustomerController.cs#L41), que exige a claim `Customers` com o valor `Write`.
2. O controller confere o `ModelState` e chama [CustomerAppService.Register](../src/Equinox.Application/Services/CustomerAppService.cs#L34), que cria um `RegisterNewCustomerCommand`.
3. O [InMemoryBus](../src/Equinox.Infra.CrossCutting.Bus/InMemoryBus.cs#L23) entrega o comando ao [CustomerCommandHandler](../src/Equinox.Domain/Commands/CustomerCommandHandler.cs#L20).
4. O handler valida os dados ([idade mínima de 18 anos](../src/Equinox.Domain/Commands/Validations/CustomerValidation.cs#L36), por exemplo), recusa e-mail repetido, anexa o `CustomerRegisteredEvent` e pede o commit.
5. [EquinoxContext.Commit](../src/Equinox.Infra.Data/Context/EquinoxContext.cs#L41) publica o evento, que o [SqlEventStore](../src/Equinox.Infra.Data/EventSourcing/SqlEventStore.cs#L20) grava na tabela `StoredEvent`. Só depois grava o cliente em `Customers`.
6. Os erros de validação voltam ao formulário pelo [BaseController](../src/Equinox.UI.Web/Controllers/BaseController.cs#L10).

**Atenção:** evento e cliente são gravados por contextos diferentes, cada um com seu `SaveChanges`. Se o segundo falhar, sobra um evento sem cliente.

As consultas não passam pelo mediador: o `CustomerAppService` lê direto dos repositórios.

## Fluxo da API

1. O cliente HTTP faz `POST /account/enter` com e-mail e senha. O [AccountController](../src/Equinox.Services.Api/Controllers/AccountController.cs#L55) confere a senha pelo Identity.
2. O [JwtBuilder](../src/Equinox.Infra.CrossCutting.Identity/API/JwtBuilder.cs#L75) devolve um JWT com as claims e roles do usuário.
3. O cliente HTTP envia `POST /customer` com `Authorization: Bearer <token>`. O middleware de autenticação valida assinatura, emissor e audiência, conforme [AspNetIdentityConfig.cs](../src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs#L87).
4. O [CustomerController](../src/Equinox.Services.Api/Controllers/CustomerController.cs#L34) exige a claim `Customers` com `Write`. O [filtro](../src/Equinox.Infra.CrossCutting.Identity/Authorization/RequerimentClaimFilter.cs#L16) responde 401 sem login e 403 sem a claim.
5. Daí até o banco, o caminho é o mesmo do site, a partir do passo 2. O [ApiController](../src/Equinox.Services.Api/Controllers/ApiController.cs#L12) responde 200, ou 400 com a lista de erros.

Os `GET` de clientes e do histórico são anônimos, na API e no site.

## Identity

- **Configuração:** fica em [AspNetIdentityConfig.cs](../src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs). O site chama `AddWebIdentityConfiguration` (cookie, Facebook e Google), e a API chama `AddApiIdentityConfiguration` (JWT).
- **Usuários:** ficam na tabela `AspNetUsers`, acessada pelo [EquinoxIdentityContext](../src/Equinox.Infra.CrossCutting.Identity/Data/EquinoxIdentityContext.cs) e criada por [esta migration](../src/Equinox.Infra.CrossCutting.Identity/Migrations/20250408033115_SQLite.cs#L29).
- **Permissões:** são claims na tabela `AspNetUserClaims`, como `Customers` = `Write,Remove`. O atributo [CustomAuthorize](../src/Equinox.Infra.CrossCutting.Identity/Authorization/CustomAuthorizeAttribute.cs) faz a checagem. Existem tabelas de roles, mas nenhum controller exige role.
- **Quem recebe permissão:** quem se registra pelo site ganha `Write` ([Register.cshtml.cs](../src/Equinox.UI.Web/Areas/Identity/Pages/Account/Register.cshtml.cs#L75)). Quem se registra por `POST /account/new` não ganha claim nenhuma ([AccountController.cs](../src/Equinox.Services.Api/Controllers/AccountController.cs#L27)) e, portanto, não consegue cadastrar clientes. O usuário de exemplo `teste@teste.com` tem `Write,Remove` ([DbMigrationHelpers.cs](../src/Equinox.UI.Web/Configurations/DbMigrationHelpers.cs#L65)).
- **Sobra:** o [ApplicationDbContext](../src/Equinox.UI.Web/Data/ApplicationDbContext.cs) do site não é registrado em lugar nenhum. O contexto em uso é o `EquinoxIdentityContext`.

## O que eu ainda não sei

Este documento vem da leitura do código. A solution compila e os 7 testes de arquitetura passam, mas o site e a API não foram executados.

- **Conteúdo dos `appsettings*.json`:** a leitura estava bloqueada. Não confirmei as connection strings, a chave e a validade do JWT, nem se esses arquivos mudam as portas.
- **Se a API sobe e funciona em Development:** ela lê a mesma `DefaultConnection` para SQL Server e para SQLite, e os dois formatos costumam ser incompatíveis.
- **Como criar o banco em SQL Server:** as migrations foram geradas para SQLite. Existe o [GenerateDataBase.sql](../sql/GenerateDataBase.sql), mas não confirmei se ele está atualizado.
- **Se os tokens dos endpoints prontos do Identity servem:** a API também expõe `/login` e `/register` ([Program.cs](../src/Equinox.Services.Api/Program.cs#L28)), que o Swagger esconde. Não testei se o token de `/login` é aceito em `/customer`.
- **Se os Dockerfiles funcionam:** os do [site](../src/Equinox.UI.Web/Dockerfile) e da [API](../src/Equinox.Services.Api/Dockerfile) usam imagens .NET 6, e os projetos são `net9.0`.
- **Qual é a versão pretendida do .NET:** a [home](../src/Equinox.UI.Web/Views/Home/Index.cshtml#L47) e a [página Sobre](../src/Equinox.UI.Web/Views/Home/About.cshtml#L76) anunciam .NET 10. O [AGENTS.md](../AGENTS.md) diz 9.0, o que bate com os `.csproj`.
- **Onde está o `setup.sh`:** o [AGENTS.md](../AGENTS.md) descreve os passos dele, mas o arquivo não está no repositório.
