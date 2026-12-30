# Migração do Equinox para .NET 10

## Context

Os 10 projetos da solution estão em `net9.0`, que saiu de suporte em 10/11/2026. O .NET 10 é LTS, com suporte até 14/11/2028. O objetivo é só migrar: sem trocar biblioteca, sem refatorar e sem corrigir problemas antigos. O site já anuncia .NET 10 e EF Core 10; depois da migração, isso passa a ser verdade.

### Decisões tomadas

| Assunto | Decisão |
|---|---|
| Licença | Nenhum pacote direto mudou de licença. O EF Core SqlServer 10.0.16 traria `Microsoft.Identity.Client.NativeInterop` 0.20.6, com licença proprietária. Para evitá-lo, fixar `Microsoft.Data.SqlClient` 7.1.2 (MIT), saída indicada na doc do EF Core 10. |
| Swagger | Manter Swashbuckle 8.1.0 e comparar o `swagger.json` antes e depois. O suporte declarado ao .NET 10 só começa na versão 10: se algo quebrar, parar e perguntar. |
| Pendências no git | A árvore está limpa: não há o que commitar. O `stash@{0}` fica intocado. |
| Branch | `net10`, a partir de `feature/pagina-sobre` (a branch atual, com 7 commits que não estão na `master`). |

**A confirmar por você:** o SqlClient 7 não traz o login Microsoft Entra ID. Se alguma connection string usa `Authentication=Active Directory...`, essa escolha não serve. Não consigo ler os `appsettings`.

## Passos

### 1. Preparação
1. Conferir `git status`. Se surgir algo pendente, commitar antes; hoje não há nada.
2. Criar a branch `net10` e salvar este plano em `docs/migracao-net10.md`.
3. Registrar o estado em .NET 9: avisos do build, resultado dos 7 testes, `swagger.json` e pacotes transitivos. Sem isso, não dá para separar problema novo de antigo.

### 2. SDK
Criar `global.json` na raiz com `version: 10.0.100` e `rollForward: latestFeature`. A máquina tem o SDK 11 e, sem esse arquivo, é ele que compila. A configuração aceita qualquer SDK 10, inclusive o do CI e o do Docker.

### 3. Projetos e pacotes
Trocar `net9.0` por `net10.0` nos 10 `.csproj` (9 em `src/`, 1 em `tests/`).

| Pacote | De | Para |
|---|---|---|
| `Microsoft.AspNetCore.*` (7 pacotes) | 9.0.3 | 10.0.16 |
| `Microsoft.EntityFrameworkCore.*` (5 pacotes) | 9.0.3 | 10.0.16 |
| `System.Security.Cryptography.Pkcs` e `.Xml`, `System.Formats.Asn1` | 9.0.3 | 10.0.16 |
| `Microsoft.VisualStudio.Web.CodeGeneration.Design` | 9.0.0 | 10.0.3 |
| `Microsoft.Data.SqlClient` (novo, só em `Equinox.Infra.CrossCutting.Identity.csproj`; os demais herdam) | não havia | 7.1.2 |

- **Não mudam:** NetDevPack, FluentValidation, Swashbuckle, Azure.Identity, Newtonsoft.Json, xunit, NetArchTest, coverlet, Test.Sdk e Containers.Tools.
- **NU1605** (versão fixada abaixo da exigida): subir só o pacote acusado, até a versão mínima exigida e se a licença for a mesma.
- **NU1510** (pacote que o framework já inclui): remover a referência, como manda a doc. Candidatos: `System.ComponentModel`, `System.ComponentModel.Annotations`, `System.Security.Claims` e `System.Formats.Asn1`. Só saem os que o build acusar.
- **NU1901 a NU1904** (vulnerabilidade): a auditoria agora inclui pacotes transitivos. Relatar, sem suprimir nem corrigir por conta própria.

### 4. CI e Docker
- `.github/workflows/dotnet-core.yml`: `9.0.x` → `10.0.x`.
- Os dois `Dockerfile`: imagens `aspnet:6.0` e `sdk:6.0` → `10.0`, e `EXPOSE 80` → `8080`, porta padrão das imagens desde o .NET 8. As imagens passam de Debian para Ubuntu.

### 5. Documentação
Atualizar só as menções à versão atual em `README.md`, `docs/arquitetura.md`, `docs/DOCUMENTACAO-DO-PROJETO.md` e `docs/ARQUITETURA-E-FUNCIONAMENTO.md`. O histórico de versões do README e o `Architecture.dgml` ficam como estão.

## Modelo recomendado por etapa

**Recomendação: Opus 5.6 do começo ao fim, nesta sessão.** A migração é pequena, o contexto já está carregado e trocar de modelo no meio obriga o novo a reprocessar a conversa. Se a prioridade for custo, divida assim:

| Etapa | Modelo | Motivo |
|---|---|---|
| 1. Preparação e 2. SDK | Sonnet 5.6 | Comandos e arquivos já definidos no plano. |
| 3. Projetos e pacotes | Opus 5.6 | Conflitos de versão, avisos do NuGet e licenças exigem julgamento. |
| 4. CI e Docker e 5. Documentação | Sonnet 5.6 | Trocas pontuais de texto e versão. |
| Verificação | Opus 5.6 | Separar falha nova de antiga e decidir quando parar e perguntar. |

- O Sonnet 5.6 custa metade do Opus 5.6 por token (US$ 2/10 contra US$ 4/20 por milhão, entrada/saída) e é mais rápido.
- O Haiku 5.5 é indicado para tarefas de alto volume, como classificação e extração, o que não é o caso. O Fable 5.2 custa o dobro do Opus e só se justifica se o Opus travar em algum problema.
- Para trocar no Claude Code: `/model`. Preços e indicações de uso: [visão geral dos modelos](https://platform.claude.com/docs/en/models/overview). A divisão por etapa é avaliação minha.

## Mudanças incompatíveis avaliadas

| Mudança | Efeito aqui |
|---|---|
| Datas no SQLite passam a UTC (impacto alto) | Baixo risco: só `LockoutEnd` é `DateTimeOffset`, em coluna de texto. Conferir as datas do histórico. |
| Cookies não redirecionam mais em endpoints de API | Não atinge o site, que não usa `[ApiController]`. A API usa JWT. |
| Razor RuntimeCompilation obsoleto | O pacote está referenciado, mas o código não o chama. Fica. |
| `WithOpenApi`, `KnownNetworks`, `WebHost` obsoletos | Não são usados. |
| EF inclui `Application Name` na conexão SQL Server | Sem efeito esperado: não há `TransactionScope`. |
| Coleções parametrizadas e colunas JSON no EF | Nenhum uso encontrado. |

Não está prevista migration nova. Se o EF acusar mudança pendente no modelo, parar e perguntar.

## Verificação

Nada toca no seu banco local: os testes usam bancos temporários, definidos por variável de ambiente.

1. `dotnet build Equinox.sln` sem erros, com os avisos comparados aos do .NET 9.
2. `dotnet test Equinox.sln --no-build`: os 7 testes passam.
3. `dotnet list package --include-transitive`: sem `NativeInterop`. Conferir a licença de todo pacote novo; se alguma for diferente, parar e perguntar.
4. **Site**, com SQLite novo: migrations e carga inicial, home, Sobre, login com o usuário de exemplo, cadastro, edição, histórico e exclusão de cliente. Repetir a abertura com uma cópia do banco atual.
5. **API**: `swagger.json` igual ao de antes. Em Staging, com um banco temporário no LocalDB criado a partir de `sql/GenerateDataBase.sql`: criar conta, obter token, `GET /customer` e um `POST` sem permissão (403). É o teste real do SqlClient 7.
6. **Docker:** compilar a imagem da API, se o Docker estiver ativo.

Site e API são testados ao mesmo tempo, depois de um único build.

## Fora do escopo

- O `Dockerfile` do site copia de `Equinox.UI.Web/`, sem o prefixo `src/`, e por isso não deve compilar. É erro antigo; só a versão da imagem muda.
- Falhas já listadas em `docs/DOCUMENTACAO-DO-PROJETO.md` (XSS no histórico, API em Development, chave JWT no repositório).
- Troca para `.slnx`, Hot Reload no lugar de RuntimeCompilation e versões novas das actions do CI.

## Ao terminar

As alterações ficam na branch `net10` **sem commit**, para sua revisão. Para desfazer, basta descartá-las e voltar para `feature/pagina-sobre`.

## Fontes

- [Migração do ASP.NET Core 9 para 10](https://learn.microsoft.com/en-us/aspnet/core/migration/90-to-100)
- [Mudanças incompatíveis do .NET 10](https://learn.microsoft.com/en-us/dotnet/core/compatibility/10)
- [Mudanças incompatíveis do ASP.NET Core 10](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/10/overview)
- [Mudanças incompatíveis do EF Core 10](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes)
- [Política de suporte do .NET](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)
- [Swashbuckle: compatibilidade](https://github.com/domaindrivendev/Swashbuckle.AspNetCore)
