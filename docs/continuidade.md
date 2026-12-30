# Continuidade

Atualizado em 28/12/2026, na branch `feature/pagina-sobre`. Último commit: `3ffa69c`.

## Próximo passo

Conferir a página 500 no celular (ou na largura de 375 px do navegador):

1. Suba o site: `DOTNET_WATCH_SUPPRESS_LAUNCH_BROWSER=1 dotnet watch --non-interactive --project src/Equinox.UI.Web`
2. Abra direto https://localhost:61666/error/500. Em Development, um erro real mostra a página de exceção do desenvolvedor, não esta.
3. Veja se o cartão cabe na tela, se o código da requisição quebra linha e se o botão volta para a home.

Se estiver tudo certo, o passo seguinte é o commit.

## Onde paramos

A página 500 ganhou um design novo, com texto em português, código da requisição e o botão "Voltar para a página inicial". Nada disso foi commitado.

| Arquivo (em `src/Equinox.UI.Web`) | Mudança |
|---|---|
| `Views/Shared/ServerError.cshtml` | View nova, só para o erro 500 |
| `Controllers/HomeController.cs` | O erro 500 usa a view nova e envia o `RequestId` |
| `Models/ErrorViewModel.cs` | Propriedade `RequestId` |
| `wwwroot/css/site.css` | Estilos `.error-card`, com ajuste para telas de até 575 px |

## Pendências

- [ ] **Página 500:** conferir no celular.
- [ ] **Commit da página 500:** aguarda pedido do Marcos.
- [ ] **Página 404:** adiada por decisão do Marcos. Continua na `Error.cshtml`, com visual antigo e texto em inglês.
- [ ] **Página 403:** mesma situação da 404, sem mudança pedida. Nunca foi testada com um usuário real sem permissão.
- [ ] **Ctrl+V para colar imagem no Claude Code:** configurado; falta o Marcos confirmar que funciona.

Não altere a 404 nem a 403 sem pedido: o design novo foi pedido só para a 500.

## Cuidados no commit

Há outras mudanças não commitadas, além da página 500:

- **Documentação e instruções:** `CLAUDE.md`, `docs/arquitetura.md`, este arquivo, `docs/ARQUITETURA-E-FUNCIONAMENTO.md`, `.gitignore`, `.claude/rules` e a remoção do `AGENTS.md`. Ficam melhor em um commit separado; confirme antes se a remoção do `AGENTS.md` é intencional.
- **Não incluir:** `src/Equinox.UI.Web/EquinoxProject.db*` (banco local) e `.claude/settings.local.json` (configuração pessoal). Adicione os arquivos pelo nome, sem `git add .`.
