# Validação da versão 1.4.0 beta 1

O objetivo desta beta é testar o fluxo de importação e manutenção de uma biblioteca do OPL. Um diagnóstico sem alertas significa que a estrutura passou nas verificações implementadas. A compatibilidade de um jogo com o hardware precisa ser verificada no console.

## Teste no console

O mantenedor informou que realizou o teste em um PS2 físico. Faltam os resultados por formato, versão do OPL e dispositivo para delimitar a compatibilidade.

## Evidências locais

Verificações feitas em Fedora 44 x86-64, com dados de teste e sem modificar a instalação do sistema.

| Área | Cobertura |
|---|---|
| Compilação | Solução em Release a partir de cópia sem bin e obj. SDK .NET 10. |
| Serviços e modelos | Testes de catálogo, backups, cancelamento, conflitos, arquivo truncado, nomes, CRC do OPL, espaço, identidade de montagem, concorrência, filtros, configurações e conversão. |
| Arquivos grandes | Imagem de 1 GiB mais quatro bytes copiada e verificada. Testes da decisão de formato nos dois lados do limite FAT32. |
| Interface | Renderização headless em português e inglês. Inicialização do executável extraído do RPM em Xvfb. |
| Distribuição | Conferência de SHA-256, teste de atualização com RPM, extração de DEB e tar.gz, execução do AppImage em modo extraído, Flatpak instalado em diretório de teste e instalador local com perfil temporário. |
| Leitura de imagem | ISO criada com genisoimage contendo SYSTEM.CNF de teste. Diagnóstico pela linha de comando. |

## Reproduzir

```bash
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
# Para guardar capturas locais da interface
mkdir -p /tmp/opl-previews
OPL_SCREENSHOTS=/tmp/opl-previews dotnet test -c Release --filter 'FullyQualifiedName~InterfaceTests'
```

Para conferir um pacote gerado localmente, execute `sha256sum -c arquivo.sha256` no diretório do pacote. Compare a versão com `opl-studio --version`. O comando `opl-studio --check PASTA` apenas lê a biblioteca.

## Critérios pendentes para uma versão estável

Use cópias descartáveis para os ensaios com mídia física. Registre versão do aplicativo, distribuição, ambiente gráfico, versão e revisão do OPL, modelo de PS2, dispositivo, sistema de arquivos, ação e resultado.

- [ ] Testar detecção, permissão, ejeção e reconexão de pendrive FAT32 e exFAT. Conferir que a pasta salva continua apontando para o dispositivo escolhido.
- [ ] Importar ISO de CD, ISO de DVD e ISO acima de 4 GiB. Conferir nomes e tamanhos no Linux, executar o diagnóstico e iniciar cada jogo no PS2.
- [ ] Validar ZSO com imagens produzidas por outra ferramenta e iniciar no console uma imagem compactada por esta versão.
- [ ] Conferir a leitura e a renomeação de jogos USBExtreme de outro gerenciador, inclusive um nome ASCII com 32 bytes.
- [ ] Conferir o resultado após cancelamento, volume cheio ou interrupção simulada. Confirmar que a biblioteca anterior e os arquivos de origem permanecem acessíveis.
- [ ] Restaurar o catálogo de uma biblioteca de teste com partes presentes. Verificar o conteúdo de um ZIP de backup em pasta separada.
- [ ] Verificar as artes locais, o download de capas, a consulta de títulos e o comportamento sem rede.
- [ ] Testar portais de arquivos e permissões do Flatpak em GNOME e KDE. Validar a instalação do DEB no Debian ou Ubuntu, além de atualização e remoção do RPM em ambiente limpo.
- [ ] Conferir o workflow no repositório que distribuirá a edição Linux. Definir assinatura dos pacotes e política de atualização para a versão estável.
