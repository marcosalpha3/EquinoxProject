# Triagem de melhorias

Decisões de 29/12/2026 sobre as 12 melhorias levantadas na revisão geral do projeto. Os números são os da revisão, que ia do mais fácil ao mais arriscado. As linhas citadas são as do código nessa data.

| Decisão | Itens |
|---|---|
| Aceitas | 1, 2, 3 e 4 |
| Adiadas para depois da migração do .NET | 5 e 6 |
| Adiadas sem prazo | 7, 8 e 9 |
| Recusadas | 10, 11 e 12 |

Os achados vêm da leitura do código, exceto o item 7, conferido no NuGet. Os itens 2, 4, 6 e 9 já constavam como reproduzidos em [DOCUMENTACAO-DO-PROJETO.md](DOCUMENTACAO-DO-PROJETO.md).

## Aceitas

| # | Onde | Problema | O que fazer | Risco | Ganho | Situação |
|---|---|---|---|---|---|---|
| 1 | `.gitignore:245` | O banco local do site, com e-mails e hashes de senha, não é ignorado pelo Git. | Acrescentar `src/Equinox.UI.Web/EquinoxProject.db*`. | Nenhum | Evita vazar os dados num `git add .` | Aplicada em 29/12/2026 |
| 2 | `src/Equinox.Application/EventSourcedNormalizers/CustomerHistory.cs:11` e `:18` | A lista é estática, e consultas simultâneas misturam históricos. A ordenação só vai até os segundos. | Usar uma lista local e ordenar pela data original do evento. | Muito baixo | Histórico correto | Aplicada em 29/12/2026 |
| 3 | `src/Equinox.UI.Web/Views/Customer/Index.cshtml:121` | Nome e e-mail entram no HTML do histórico sem escape (XSS). | Montar as células com `.text()`. | Muito baixo | Fecha a falha de segurança mais grave | Aplicada em 29/12/2026 |
| 4 | `src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs:119` | Sem as chaves do Facebook ou do Google, o site responde 500. | Registrar cada provedor só se as chaves existirem. | Baixo | O site funciona sem login social | | Aplicada em 30/12/2026 |

## Adiadas para depois da migração do .NET

| # | Onde | Problema | O que fazer | Risco | Ganho |
|---|---|---|---|---|---|
| 5 | `src/Equinox.Domain/Commands/Validations/CustomerValidation.cs:12` e `:25`; `src/Equinox.Application/ViewModels/CustomerViewModel.cs:21` | O comando aceita nome de até 150 caracteres, e o e-mail não tem limite, mas as colunas têm 100. No SQL Server, um e-mail longo deve dar 500. | Limitar ambos a 100. | Baixo | Mensagem clara em vez de 500 |
| 6 | `src/Equinox.Domain/Commands/CustomerCommandHandler.cs:43` | Editar um id inexistente dá 500 e ainda grava o evento "Updated". | Conferir se o cliente existe, sem tracking, e devolver `ValidationResult`. | Baixo | Erro tratado e histórico sem evento falso |

## Adiadas sem prazo

| # | Onde | Problema | O que fazer | Risco | Ganho |
|---|---|---|---|---|---|
| 7 | `src/Equinox.Infra.Data/Equinox.Infra.Data.csproj:16-17` | `System.Security.Cryptography.Pkcs` e `.Xml` 9.0.3 têm alertas de gravidade alta. O SQLite nativo, transitivo, também. | Atualizar para versões corrigidas. | Baixo a médio | Remove alertas conhecidos |
| 8 | `tests/Equinox.Tests.Architecture/DomainTests.cs:9` | Só há testes de arquitetura, nenhum de regra de negócio. | Testar handler, validações e histórico com xUnit e um repositório falso. | Baixo, mas trabalhoso | Segurança para mudar o código |
| 9 | `src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs:42`; `src/Equinox.Services.Api/Configurations/DatabaseConfig.cs:13` | Em Development, a API usa SQLite no Identity e SQL Server nos clientes, com a mesma connection string. O login falha. | Usar um único provedor por aplicação nos três contextos. | Médio: o código é comum ao site | API utilizável em Development |

## Recusadas

O motivo da recusa não foi registrado. Os problemas descritos continuam no código.

| # | Onde | Problema | Proposta recusada | Risco | Ganho |
|---|---|---|---|---|---|
| 10 | `src/Equinox.UI.Web/Areas/Identity/Pages/Account/Register.cshtml.cs:75`; `src/Equinox.UI.Web/Controllers/CustomerController.cs:14`; `src/Equinox.Services.Api/Controllers/CustomerController.cs:20` | Toda conta nova do site ganha `Write`, e qualquer visitante lê e-mails e datas de nascimento. | Exigir login nas consultas e conceder `Write` por um administrador. | Médio a alto: muda o acesso, e não há tela para dar permissão | Protege dados pessoais |
| 11 | `src/Equinox.Infra.Data/Mappings/CustomerMap.cs:19` | O e-mail único só é checado no código, então dois cadastros simultâneos podem passar. | Criar índice único por migration e no `sql/GenerateDataBase.sql`, e tratar o conflito. | Alto: falha se já houver duplicados | O banco garante a regra |
| 12 | `src/Equinox.Infra.Data/Context/EquinoxContext.cs:49` | O evento é gravado antes do cliente, em outra transação. Se o cliente falhar, sobra um evento falso. | Usar a mesma conexão e transação nos dois contextos. | Alto: afeta toda escrita, em SQLite e SQL Server | Histórico confiável |
