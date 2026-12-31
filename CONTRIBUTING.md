# Contribuir com o OPL Studio

Para relatar um problema ou propor um recurso, use os [formulários de issues](https://github.com/RanndaLL0/opl-studio/issues/new/choose). Dê preferência a exemplos pequenos e fictícios. Não envie jogos, BIOS, saves, caminhos pessoais ou credenciais.

## Desenvolvimento

1. Crie uma branch a partir de `main` e use o SDK .NET 10.
2. Execute `dotnet test -c Release`. O teste de divisão exige pouco mais de 1 GiB no diretório temporário. Use `--filter 'Category!=Large'` se necessário.
3. Inicie com `dotnet run --project PS2IsoManager` e use uma biblioteca descartável.
4. Ao alterar uma operação de arquivo, inclua um caso de falha que verifique a preservação do original. Mantenha as mensagens da interface em português e inglês.
5. Abra uma pull request com o objetivo, as modificações e os testes feitos. Indique o dispositivo e a versão do OPL apenas se houver teste físico.

A página pública fica em `docs/`. Para uma prévia local, execute `python3 -m http.server 8080 --directory docs --bind 127.0.0.1`.
