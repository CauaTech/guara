# Guará Antivírus · Kit de Marca v1.0

Data: 27/11/2026

Tudo o que é preciso para aplicar a marca do Guará no programa, no site e nas redes. **Comece abrindo `01-Manual/manual-da-marca.html` no navegador.**

---

## O que tem em cada pasta

| Pasta | Conteúdo | Para quem |
|---|---|---|
| `01-Manual` | Manual completo da marca (abre offline no navegador) | todos |
| `02-Logos/svg` | Símbolo, logo horizontal e vertical, versões mono, ícone do app, logotipo só texto | design, site |
| `02-Logos/png` | Os mesmos em PNG com fundo transparente, de 64 a 1600 px | redes, documentos |
| `03-Icones` | `guara.ico` e `guara-app.ico` (16 a 256 px) e ícones da bandeja | **programação** |
| `04-Cores-e-Fontes` | `cores.css`, `cores.json`, `Guara.Cores.xaml`, `fontes.md` e a pasta `fontes/` com os arquivos .ttf e as licenças | **programação**, site |
| `05-Textos` | Mensagens prontas da interface e textos de divulgação | programação, redes |
| `06-Pagina-de-Apoio` | `apoie.html`, a página de doação pronta para subir no site | site |
| `07-Redes-Sociais` | Posts 1080×1080, capa do GitHub, banner 1500×500 (SVG editável) | redes |

`fundo-claro` = usar sobre fundo claro. `fundo-escuro` = usar sobre fundo escuro (o texto é claro, então fica invisível se você abrir num visualizador de fundo branco; isso é normal).

---

## Para quem está programando

### Ícone do executável

`03-Icones/guara.ico` tem 9 tamanhos (16, 20, 24, 32, 40, 48, 64, 128, 256 px).

- **.NET (WPF / WinForms / WinUI)**, no `.csproj`:
  ```xml
  <PropertyGroup>
    <ApplicationIcon>guara.ico</ApplicationIcon>
  </PropertyGroup>
  ```
- **C/C++ (Win32)**, no `.rc`: `IDI_APP ICON "guara.ico"`
- **Instalador Inno Setup**: `SetupIconFile=guara.ico`
- **Instalador NSIS**: `!define MUI_ICON "guara.ico"`

### Ícone da bandeja (perto do relógio)

| Arquivo | Quando usar |
|---|---|
| `bandeja/bandeja-protegido.ico` | estado normal |
| `bandeja/bandeja-alerta.ico` | há item novo na toca (quarentena) que a pessoa ainda não viu |
| `bandeja/bandeja-pausado.ico` | proteção pausada pela pessoa |

Exemplo em C# (WinForms `NotifyIcon`):
```csharp
var tray = new NotifyIcon {
    Icon = new Icon("bandeja-protegido.ico"),
    Text = "Guará Antivírus · protegido",
    Visible = true
};
// ao encontrar ameaça:
tray.Icon = new Icon("bandeja-alerta.ico");
tray.Text = "Guará Antivírus · 1 item na toca";
```

### Cores

- WPF/WinUI: copie `Guara.Cores.xaml` para o projeto e junte em `App.xaml` (instruções no topo do arquivo).
- Web/Electron: `cores.css` (tema claro e escuro automáticos).
- Qualquer outra coisa: `cores.json`.

**Regras rápidas:** destaque = Pelagem `#D2652D`. Texto sobre botão de Pelagem = Crina `#1B1A1E`, **nunca branco**. Verde e vermelho só para estado.

### Fontes

Os arquivos .ttf estão em `04-Cores-e-Fontes/fontes/` (licença OFL, pode embutir no instalador). Instruções em `04-Cores-e-Fontes/fontes.md`. Se não der para embutir, use Segoe UI Variable (já vem no Windows 11).

### Textos

Ver `05-Textos/textos-da-interface.md`: tela inicial, verificação, toca, notificações, erros, instalador e desinstalador.

---

## Antes de divulgar (pendências)

- [ ] Pesquisar e registrar “Guará” no INPI, classes 9 e 42 (software e serviços de tecnologia)
- [ ] Registrar o domínio (sugestões: `guara-antivirus.org`, `guaraav.org`)
- [ ] Confirmar que a licença da base de hashes permite redistribuir dentro de um programa gratuito
- [ ] Comprar certificado de assinatura de código (sem ele o Windows SmartScreen alerta contra o instalador)
- [ ] Ler os requisitos atuais do Microsoft Virus Initiative (MVI), necessário para o Guará aparecer como antivírus na Segurança do Windows
- [ ] Trocar chave Pix, links de apoio e valores de exemplo em `06-Pagina-de-Apoio/apoie.html`
- [ ] Escolher a licença de código aberto e colocar na tela Sobre

## Sobre os posts das redes (SVG)

Os posts usam as fontes Unbounded, Instrument Sans e JetBrains Mono. Abra o SVG no **navegador** (as fontes carregam da internet) ou instale as fontes da pasta `04-Cores-e-Fontes/fontes/` antes de abrir no Figma, Inkscape ou Canva. Para gerar PNG: abra no Inkscape e use *Arquivo → Exportar*, ou importe no Figma/Canva e exporte.

O logo e o símbolo **não** dependem de fonte: são desenho vetorial puro.
