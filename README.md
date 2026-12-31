# OPL Studio para Linux

[**Baixar 1.4.0 beta 1**](https://github.com/RanndaLL0/opl-studio/releases/tag/v1.4.0-beta.1) · [Site oficial](https://ranndall0.github.io/opl-studio/) · [English](docs/english.md) · [Formato USBExtreme](docs/usbextreme.md) · [Checklist de validação](docs/validation.md)

Gerenciador gratuito de bibliotecas do [Open PS2 Loader](https://github.com/ps2homebrew/Open-PS2-Loader). Organize imagens, prepare um pendrive ou cartão SD e verifique arquivos antes de usar o PS2. A importação, o diagnóstico e os backups funcionam offline.

![Biblioteca do OPL Studio no Linux com dados de teste](images/linux-library.png)

Este projeto independente adapta o [PS2 ISO Manager de Imad Ali Mahović](https://github.com/imadali120/PS2IsoManager) para Avalonia e .NET 10. A edição Linux está em beta. Faça os primeiros testes com uma cópia da sua biblioteca. O mantenedor já realizou um teste em PS2 físico. A cobertura por dispositivo, formato e revisão do OPL ainda está sendo documentada.

## Instalar

Os [pacotes da beta pública](https://github.com/RanndaLL0/opl-studio/releases/tag/v1.4.0-beta.1) incluem o runtime .NET. Escolha apenas um formato compatível com seu sistema. No diretório do pacote, confira o arquivo com `sha256sum -c NOME_DO_PACOTE.sha256`. Os pacotes desta beta não são assinados.

| Sistema | Comando na pasta do pacote |
|---|---|
| Fedora 44 x86-64 | `sudo dnf install ./opl-studio-1.4.0-0.2.beta1.fc44.x86_64.rpm` |
| Debian ou Ubuntu x86-64 | `sudo apt install ./OPL-Studio-1.4.0-beta.1-linux-x64.deb` |
| Flatpak | `flatpak install --user ./OPL-Studio-1.4.0-beta.1-linux-x64.flatpak` |
| AppImage | `chmod +x OPL-Studio-1.4.0-beta.1-linux-x64.AppImage` e depois `./OPL-Studio-1.4.0-beta.1-linux-x64.AppImage` |
| Portátil | Extraia o arquivo `.tar.gz` em uma pasta vazia e execute `./opl-studio/PS2IsoManager` |

O Flatpak usa o runtime `org.freedesktop.Platform//25.08`. Ele precisa de acesso a mídias removíveis em `/run/media` e `/media`. Para outras pastas, use o seletor de arquivos. A identificação do sistema de arquivos pode ser limitada pelo portal. Em caso de dúvida, escolha o perfil na revisão do lote. O aplicativo usa X11 ou XWayland.

## Preparar uma biblioteca

1. Monte o dispositivo pelo gerenciador de arquivos do Linux. Em **Abrir pasta**, selecione a raiz, por exemplo `/run/media/usuario/PS2`. Também é possível preparar uma pasta local.
2. Se a biblioteca já existe, execute **Diagnóstico** e **Backup de dados**. Salve o ZIP em outro dispositivo.
3. Arraste ISOs ou ZSOs para a janela ou use **Importar jogos**. Revise o ID, o título e a mídia. A escolha de CD/DVD usa o tamanho como estimativa. Corrija-a quando necessário.
4. Escolha o formato. O padrão mantém a comparação byte a byte ativada. O aplicativo copia um jogo por vez e mostra o resultado do lote. Cancelar interrompe o item em andamento e preserva os já concluídos.
5. Execute **Diagnóstico** novamente e ejete o dispositivo pelo Linux antes de removê-lo.

![Tela de revisão do lote](images/linux-import.png)

### Qual formato escolher?

| Modo | Resultado |
|---|---|
| Automático | FAT32 e pastas de formato desconhecido usam o limite de 4 GiB menos 1 byte. Em exFAT ou compartilhamento CIFS reconhecido, a ISO permanece inteira. |
| FAT32 | Divide ISOs que excedem o limite em partes de 1 GiB e registra o jogo em `ul.cfg`. |
| ISO direta | Mantém a imagem inteira em `DVD/` ou `CD/`. O limite real de um volume FAT32 continua valendo. |
| USBExtreme | Divide a ISO mesmo quando ela cabe inteira. Confira a sugestão de título ASCII de até 32 bytes. |

O [suporte a exFAT no OPL](https://github.com/ps2homebrew/Open-PS2-Loader#usbmx4sioilink) começa na versão 1.2.0 beta rev1880. Confirme a versão instalada no console. O programa não formata nem desfragmenta o dispositivo.

## Ferramentas

- Pesquise por nome ou ID, alterne entre lista e grade, marque favoritos e filtre por mídia, formato, capas ou alertas. **Exportar CSV** usa os resultados visíveis.
- **Copiar ISOs e ZSOs** abre uma segunda biblioteca e mostra os arquivos diretos do filtro atual para revisão. O programa não apaga os jogos da origem nem espelha exclusões.
- **Exportar ISO** reúne partes USBExtreme ou descompacta ZSO. **Exportar ZSO** comprime uma ISO com setores de 2048 bytes usando LZ4. Escolha um arquivo novo. Para levar um ZSO grande a FAT32, exporte-o como ISO em uma pasta compatível e importe a ISO.
- **Comparar** lê o original e a cópia. Para USBExtreme escolha a ISO original, para ZSO escolha o ZSO original. O CRC mostrado nos jogos divididos é calculado sobre o nome.
- **Artes locais** importa capa, contracapa, fundo, logotipo e capturas em PNG redimensionado. Artes existentes são preservadas. **Baixar capas** busca as ausentes no [ps2-covers](https://github.com/xlenore/ps2-covers). **Buscar título** consulta o PSX Data Center. Essas consultas enviam o ID do jogo ao serviço escolhido.
- **Editar CFG** abre o arquivo de texto do jogo em `CFG/`. Revise os valores para a versão do OPL antes de salvar. A cópia anterior fica em `.cfg.bak`. A edição é por ID e afeta jogos que compartilham aquele ID.

### Segurança e recuperação

O backup ZIP contém `ul.cfg`, a cópia anterior e os arquivos diretamente em `CFG/` e `VMC/`, quando presentes. As imagens, as partes e as artes precisam de cópia separada. **Excluir jogo** remove os arquivos do jogo de modo permanente após confirmação. Restaurar o catálogo sozinho não recupera jogos excluídos.

Antes de substituir um catálogo existente, o aplicativo grava `ul.cfg.bak`. Um índice inválido bloqueia edições. Em **Diagnóstico**, se o backup for legível e as partes existirem, é possível revisar os registros e confirmar a restauração. O arquivo danificado é mantido com sufixo `.damaged-…`. Interrupções de energia e remoção física durante a gravação podem deixar arquivos pendentes. Confira o relatório e preserve os originais antes de tentar reparar.

**Atalhos** — Ctrl+O importa jogos, F5 atualiza, F2 renomeia e Ctrl+Delete solicita exclusão. As preferências e o último erro ficam em `$XDG_DATA_HOME/PS2IsoManager/`, normalmente `~/.local/share/PS2IsoManager/`. Revise os caminhos pessoais no log antes de compartilhá-lo.

## Compilar e testar

Use o SDK .NET 10. Execute na pasta que contém a solução e os arquivos Avalonia desta edição.

```bash
dotnet restore
dotnet test -c Release
dotnet run --project PS2IsoManager
# Diagnóstico sem interface ou gravação
dotnet run --project PS2IsoManager -- --check /caminho/da/biblioteca
```

O diagnóstico retorna 0 sem ocorrências, 1 com ocorrências e 2 se não conseguir ler o destino. O teste de divisão grava temporariamente pouco mais de 1 GiB. Para rodar apenas os testes menores use `dotnet test --filter 'Category!=Large'`.

| Comando | Requisitos adicionais |
|---|---|
| `./linux/install.sh` | Instala o aplicativo no perfil do usuário. Para remover, use `./linux/install.sh --uninstall`. |
| `./linux/build-rpm.sh` | rpm-build |
| `./linux/package.sh portable` | tar e gzip |
| `./linux/package.sh deb` | ar, tar e gzip |
| `./linux/package.sh appimage` | appimagetool |
| `./linux/package.sh flatpak` | Flatpak e org.freedesktop.Platform//25.08 |

Os scripts geram pacotes para a arquitetura da máquina. A validação local foi feita em x86-64. O workflow em `.github/workflows/linux.yml` testa o código e gera artefatos sem publicar uma versão pública.

## Participar da beta

[Relate uma falha](https://github.com/RanndaLL0/opl-studio/issues/new/choose) com a distribuição Linux, o pacote escolhido, o tipo de dispositivo e o resultado esperado. Remova informações pessoais dos registros. Use dados fictícios para demonstrar problemas.

[Histórico de versões](CHANGELOG.md) · [Como contribuir](CONTRIBUTING.md)

## Créditos e licença

[Licença MIT](LICENSE). Agradecimentos ao projeto original, ao Open PS2 Loader, à comunidade de preservação do PS2 e aos mantenedores do Avalonia e K4os.Compression.LZ4.
