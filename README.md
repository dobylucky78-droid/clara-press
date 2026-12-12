# Clara Press

Programa de código aberto para **escrever, revisar e publicar o site da paróquia** como um **Livro Tombo digital**:
a história da comunidade, os acontecimentos e as celebrações, com fotos, animações e vídeos. Feito pela Pascom da
Paróquia São José Operário (Ilha do Governador, RJ). É da família
[MiguelAngelus](https://github.com/dobylucky78-droid/miguelangelus).

## O que faz

- **Equipe com papéis**: editor (escreve), revisor (revisa e publica) e administrador. Cada pessoa entra com
  usuário e senha no próprio programa; ninguém precisa de conta no GitHub ou no Google.
- **Rascunho → revisão → publicação**, com o nome de quem escreveu e de quem publicou em cada mudança.
- **Fotos e vídeos** reduzidos sozinhos para a internet; os originais ficam guardados na redação.
- **Vários sites** no mesmo programa: cada site entra por um **arquivo do site** (`.clarapress`) protegido por um
  código; quem recebe abre o arquivo com dois cliques e digita o código.
- **Aparência simples**: temas, cor de destaque, fonte dos títulos, logos da paróquia e da Pascom, rodapé.
- **Redação na nuvem**: rascunhos, registros, fotos originais e a equipe ficam numa pasta do **Google Drive** da
  paróquia (o programa só enxerga a pasta que ele mesmo cria) ou num repositório privado do GitHub.
- **O site publicado** fica no **GitHub Pages** (gratuito), em HTML simples, rápido e fácil de guardar.

## Baixar

O programa pronto (assinado) fica em **Releases**: baixe o **`Instalar-Clara-Press.exe`** e instale (não pede
administrador). Para atualizar, instale a versão nova por cima: os sites, a equipe e os rascunhos ficam.

## Pastas

- `programa/` — a Clara Press (.NET 8, tela em HTML com WebView2)
  - `web/` — a tela do programa
  - `modelo-site/` — o modelo do site gerado (HTML/CSS)
- `marca/` — ícone
- `instalador/` — instalador (Inno Setup 6) e `gerar_versao_press.ps1`, que publica, assina e monta a versão

## Compilar

Precisa do .NET 8 SDK. Para rodar, o computador precisa do **WebView2** (já vem no Windows 10/11).

```
cd programa
dotnet publish ClaraPress.csproj -c Release -o ..\saida
```

## Dados e privacidade

- Senhas da equipe guardadas só como hash; chaves do GitHub e do Google cifradas no computador (DPAPI do Windows).
- O arquivo do site (`.clarapress`) é cifrado (AES-GCM) com o código que o administrador passa à parte.
- Nada passa por servidor nosso: o programa fala direto com o GitHub e com o Google Drive da paróquia.

## Créditos

- **Miguel Aurelio Dutra Martins** — criou o MiguelAngelus
- **Marcio Aurelio Rios Martins** — idealizou e desenvolveu a Clara Press

## Licença

MIT — veja `LICENSE`. Componentes de terceiros mantêm as suas licenças (WebView2: Microsoft).