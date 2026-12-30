# Triagem de melhorias

Decisões de 29/12/2026 sobre as 12 melhorias levantadas na revisão geral do projeto. Os números são os da revisão, que ia do mais fácil ao mais arriscado. As linhas citadas são as do código nessa data.

| Decisão | Itens |
|---|---|
| **Prioridade máxima na próxima leva** | 9 |
| Aceitas | 1, 2 e 3 |
| Adiadas para depois da migração do .NET | 4, 5 e 6 |
| Adiadas sem prazo | 7 e 8 |
| Recusadas | 10, 11 e 12 |

Os achados vêm da leitura do código, exceto o item 7, conferido no NuGet. Os itens 2, 4, 6 e 9 já constavam como reproduzidos em [DOCUMENTACAO-DO-PROJETO.md](DOCUMENTACAO-DO-PROJETO.md).

## Prioridade máxima: próxima leva

### 9. A API não funciona em Development

Estava adiado sem prazo. Em 30/12/2026, passou a ser o primeiro item da próxima leva de correções. **Situação: aberto.**

São duas causas independentes. Corrigir só uma não basta.

| | Causa A: falta o banco | Causa B: provedores misturados |
|---|---|---|
| Sintoma | `GET /customer` responde 500 | `POST /account/new` responde 500, e o login também falha |
| Mensagem | `Cannot open database "Equinox" requested by the login` | `Connection string keyword 'server' is not supported` |
| Origem | A API não cria o banco: é preciso executar `sql/GenerateDataBase.sql` | Em Development, o Identity usa SQLite, mas a connection string é de SQL Server |
| Onde | `src/Equinox.Services.Api/Configurations/DatabaseConfig.cs:13` e `:16` | `src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs:42` a `:46` |
| Como foi confirmada | Log da API em 30/12/2026, em .NET 10 | Teste registrado no item 4 de [DOCUMENTACAO-DO-PROJETO.md](DOCUMENTACAO-DO-PROJETO.md); não repetido em .NET 10 |

A migração para o .NET 10 não causou o problema. Em Staging, com um banco criado pelo script, conta, login, permissões e cadastro de clientes funcionaram em .NET 9 e em .NET 10.

**Reproduzir:** suba a API em Development, sem o banco `Equinox`, e chame `GET /customer` e `POST /account/new`.

**Correção proposta:**

1. Fazer a API usar SQL Server nos três contextos, em qualquer ambiente. O site continua com SQLite em Development. Como `AddIdentityDbContext` é comum aos dois, a escolha do provedor precisa vir de cada aplicação.
2. Criar o banco local com `sql/GenerateDataBase.sql`, que já inclui as tabelas do Identity, e deixar esse passo claro nas instruções de execução.

**Risco:** médio, porque o código do Identity é comum ao site.

**Pronto quando:**

- [ ] Em Development, a API cria conta, devolve o token e responde 200 em `GET /customer`.
- [ ] `POST /customer` responde 401 sem token e 403 sem permissão, e grava com a permissão `Write`.
- [ ] O site continua funcionando com SQLite em Development, com login e cadastro.
- [ ] A build e os 7 testes de arquitetura passam.
- [ ] O `CLAUDE.md` e o item 4 de `DOCUMENTACAO-DO-PROJETO.md` refletem a correção.

**Até lá:** execute o script e suba a API em Staging, como descrito na seção 2.7 de [DOCUMENTACAO-DO-PROJETO.md](DOCUMENTACAO-DO-PROJETO.md).

## Aceitas

| # | Onde | Problema | O que fazer | Risco | Ganho | Situação |
|---|---|---|---|---|---|---|
| 1 | `.gitignore:245` | O banco local do site, com e-mails e hashes de senha, não é ignorado pelo Git. | Acrescentar `src/Equinox.UI.Web/EquinoxProject.db*`. | Nenhum | Evita vazar os dados num `git add .` | Aplicada em 29/12/2026 |
| 2 | `src/Equinox.Application/EventSourcedNormalizers/CustomerHistory.cs:11` e `:18` | A lista é estática, e consultas simultâneas misturam históricos. A ordenação só vai até os segundos. | Usar uma lista local e ordenar pela data original do evento. | Muito baixo | Histórico correto | Aplicada em 29/12/2026 |
| 3 | `src/Equinox.UI.Web/Views/Customer/Index.cshtml:121` | Nome e e-mail entram no HTML do histórico sem escape (XSS). | Montar as células com `.text()`. | Muito baixo | Fecha a falha de segurança mais grave | Aplicada em 29/12/2026 |

## Adiadas para depois da migração do .NET

| # | Onde | Problema | O que fazer | Risco | Ganho |
|---|---|---|---|---|---|
| 4 | `src/Equinox.Infra.CrossCutting.Identity/Configuration/AspNetIdentityConfig.cs:119` | Sem as chaves do Facebook ou do Google, o site responde 500. | Registrar cada provedor só se as chaves existirem. | Baixo | O site funciona sem login social |
| 5 | `src/Equinox.Domain/Commands/Validations/CustomerValidation.cs:12` e `:25`; `src/Equinox.Application/ViewModels/CustomerViewModel.cs:21` | O comando aceita nome de até 150 caracteres, e o e-mail não tem limite, mas as colunas têm 100. No SQL Server, um e-mail longo deve dar 500. | Limitar ambos a 100. | Baixo | Mensagem clara em vez de 500 |
| 6 | `src/Equinox.Domain/Commands/CustomerCommandHandler.cs:43` | Editar um id inexistente dá 500 e ainda grava o evento "Updated". | Conferir se o cliente existe, sem tracking, e devolver `ValidationResult`. | Baixo | Erro tratado e histórico sem evento falso |

## Adiadas sem prazo

| # | Onde | Problema | O que fazer | Risco | Ganho |
|---|---|---|---|---|---|
| 7 | `src/Equinox.Infra.Data/Equinox.Infra.Data.csproj:16-17` | `System.Security.Cryptography.Pkcs` e `.Xml` 9.0.3 têm alertas de gravidade alta. O SQLite nativo, transitivo, também. | Atualizar para versões corrigidas. | Baixo a médio | Remove alertas conhecidos |
| 8 | `tests/Equinox.Tests.Architecture/DomainTests.cs:9` | Só há testes de arquitetura, nenhum de regra de negócio. | Testar handler, validações e histórico com xUnit e um repositório falso. | Baixo, mas trabalhoso | Segurança para mudar o código |

## Recusadas

O motivo da recusa não foi registrado. Os problemas descritos continuam no código.

| # | Onde | Problema | Proposta recusada | Risco | Ganho |
|---|---|---|---|---|---|
| 10 | `src/Equinox.UI.Web/Areas/Identity/Pages/Account/Register.cshtml.cs:75`; `src/Equinox.UI.Web/Controllers/CustomerController.cs:14`; `src/Equinox.Services.Api/Controllers/CustomerController.cs:20` | Toda conta nova do site ganha `Write`, e qualquer visitante lê e-mails e datas de nascimento. | Exigir login nas consultas e conceder `Write` por um administrador. | Médio a alto: muda o acesso, e não há tela para dar permissão | Protege dados pessoais |
| 11 | `src/Equinox.Infra.Data/Mappings/CustomerMap.cs:19` | O e-mail único só é checado no código, então dois cadastros simultâneos podem passar. | Criar índice único por migration e no `sql/GenerateDataBase.sql`, e tratar o conflito. | Alto: falha se já houver duplicados | O banco garante a regra |
| 12 | `src/Equinox.Infra.Data/Context/EquinoxContext.cs:49` | O evento é gravado antes do cliente, em outra transação. Se o cliente falhar, sobra um evento falso. | Usar a mesma conexão e transação nos dois contextos. | Alto: afeta toda escrita, em SQLite e SQL Server | Histórico confiável |
