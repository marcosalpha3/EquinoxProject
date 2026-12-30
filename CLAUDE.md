# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Comandos

```bash
dotnet build Equinox.sln
dotnet test Equinox.sln
dotnet test Equinox.sln --filter "FullyQualifiedName~DomainTests"   # uma classe ou um teste
```

**Site** (https://localhost:61666): inicie em segundo plano e monitore a saída até aparecer `Now listening on` ou um erro. Só então acesse as páginas.

```bash
DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER=1 dotnet watch --non-interactive --project src/Equinox.UI.Web
```

**API** (https://localhost:5001/swagger): também em segundo plano. Defina o ambiente à mão: o SDK rejeita o `launchSettings.json` da API (`dotnetRunMessages` está como texto) e, sem ele, a API sobe em Production e quebra com `NullReferenceException` em `AddJwtSupport`.

```bash
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="https://localhost:5001;http://localhost:5000" \
  dotnet run --no-launch-profile --project src/Equinox.Services.Api
```

- O site usa SQLite em Development e cria o banco sozinho. A API exige um SQL Server com o banco `Equinox`; sem ele, o Swagger abre, mas `/customer` responde 500.
- Encerre o site e a API antes de compilar: em execução, eles podem bloquear as DLLs.

## Convenções

- Textos da interface sempre em português, inclusive validações e `AddError`, que aparecem na tela. Ainda há textos antigos em inglês: não os use como modelo.
- Código e rotas de clientes em inglês; mensagens de commit em português, no presente ("Adiciona…", "Reformula…").
- Falha de negócio volta como `ValidationResult`, não como exceção.
- O mediador é o `NetDevPack.SimpleMediator`, não o MediatR. O mapeamento é manual, em `CustomerExtensions`, sem AutoMapper.
- Permissão é por claim, com `[CustomAuthorize("Customers", "Write")]`, não por role.

## Antes de alterar

- Não adicione pacotes sem autorização.
- Não faça commits sem solicitação. Nunca inclua `src/Equinox.UI.Web/EquinoxProject.db*`, que é gerado localmente e não está no `.gitignore`.
- Com o site rodando em segundo plano, não rode `dotnet build` nem `dotnet run` do site: o `dotnet watch` já compila, e um build concorrente trava o arquivo (erro MSB3027).
- Comando, evento, serviço ou repositório novo: registre em `NativeInjectorBootStrapper`. Não há varredura automática.
- `Equinox.Domain` não pode usar tipos de outros projetos da solution, embora o `.csproj` referencie Bus e Domain.Core. O build passa; os testes de arquitetura falham.
- Para alterar uma entidade, chame `Update` no repositório: o `EquinoxContext` desliga o tracking.
- Migrations: há três contextos, então `--context` é obrigatório. O `dotnet-ef` não vem com o repositório.

## Arquitetura

Consulte `docs/arquitetura.md` ao mexer em camadas, no fluxo de comandos e eventos, no Identity ou nos bancos.
