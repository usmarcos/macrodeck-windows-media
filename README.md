# Mídia do Windows (plugin para Macro Deck 3)

Plugin local para o Macro Deck com duas partes:

- **Reprodutor "Mídia do Windows":** um provedor de música para o widget nativo *Reprodutor de música*. Lê as sessões de mídia do Windows (SMTC) e entrega título, artista, capa, progresso e controles (play/pause, próxima, anterior). O Spotify continua com a integração própria; o widget mostra o player que começou a tocar por último.
- **Widget "Notificações do Windows":** mostra as últimas notificações do Windows em cartões, com imagem quando a notificação tem uma em arquivo local. Se adapta ao formato do tile (3 cartões em tile quadrado, 5 em tile alto, 4 em duas colunas em tile largo).

## Capturas

As imagens abaixo usam dados fictícios.

**Reprodutor "Mídia do Windows"** (widget nativo *Reprodutor de música* com capa, progresso e controles):

<p align="center"><img src="docs/midia-2x2.png" alt="Widget de mídia com capa, título, artista e barra de progresso" width="260"></p>

**Widget "Notificações do Windows"** se adapta ao formato do tile (2x2, 2x4 e 4x2):

<p align="center">
  <img src="docs/notificacoes-2x2.png" alt="Notificações em tile 2x2" width="260">
  <img src="docs/notificacoes-2x4.png" alt="Notificações em tile 2x4" width="260">
</p>
<p align="center">
  <img src="docs/notificacoes-4x2.png" alt="Notificações em tile 4x2" width="520">
</p>

## Requisitos

- Windows 10/11, Macro Deck 3.0 ou superior.
- .NET SDK 10 e o CLI de plugins: `dotnet tool install --global MacroDeck.Plugin.Cli`.

## Compilar e empacotar

```powershell
macrodeck-plugin build --source . --output ./artifacts --force
macrodeck-plugin validate --artifact ./artifacts/com.marcossantos.windows-media-<versão>.macroDeckPlugin
```

O `NuGet.config` desta pasta usa só o nuget.org, para o restore não depender de feeds privados configurados na máquina.

## Instalar

O pacote não é assinado, então o Macro Deck exige consentimento na tela: **Integrações > Instalar de arquivo…**, escolha o `.macroDeckPlugin` e marque o aviso de pacote não assinado.

## Visualizar sem instalar

```powershell
macrodeck-plugin preview render --project . --cells 2x2 --cells 2x4 --cells 4x2 --output previews
```

## Ajuste de tamanho do texto

Crie ou edite `%APPDATA%\MacroDeck\windows-media\settings.json`:

```json
{ "textScale": 1.0 }
```

Valores entre 0,4 e 2,5. O deck atualiza em poucos segundos.

## Como funciona

- As notificações vêm do banco do Centro de Ações (`%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db`), lido de uma cópia temporária. O plugin guarda um histórico próprio (30 itens) em `%APPDATA%\MacroDeck\windows-media\notifications.json`, porque o Windows apaga o toast do banco quando você o limpa.
- Permissão declarada no manifest: `fs:user-files`.

## Publicação

Cada GitHub Release dispara `.github/workflows/release.yml`, que usa o workflow oficial do Macro Deck para compilar (num runner Windows, porque o plugin usa a API de mídia do Windows) e enviar o build ao Creator Portal. O Portal revisa e assina; não há chave nem segredo neste repositório.

## Aviso sobre IA

O plugin não usa IA em tempo de execução. Parte do código, dos textos e do ícone foi criada com ajuda de IA e revisada e testada pelo publicador. Isso está declarado no manifest.

## Limitações

- Só imagens em arquivo local; imagens da internet e de pacotes de apps (`ms-appdata:`) não são carregadas.
- O Windows não expõe volume por sessão de mídia, então a ação de volume do player não faz nada.
