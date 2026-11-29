<div align="center">

# Guará 🦊

**Antivírus gratuito e de código aberto para Windows.**
Sem anúncio, sem venda de dados, sem versão paga.

[![Licença MIT](https://img.shields.io/badge/licença-MIT-D2652D)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Windows](https://img.shields.io/badge/Windows-10%20e%2011-0078D4)](#baixar)
[![Versão](https://img.shields.io/github/v/release/CauaTech/guara?include_prereleases&label=versão&color=D2652D)](https://github.com/CauaTech/guara/releases)

[**Baixar**](https://github.com/CauaTech/guara/releases/latest) ·
[Site](https://guara.thecorp.com.br) ·
[Conferir um arquivo](https://guara.thecorp.com.br/base)

![Tela inicial do Guará](docs/imagens/tela-inicio.png)

</div>

## O que ele faz

- **Vigia a pasta Downloads.** Todo programa, script, instalador ou compactado que chega é verificado assim que o download termina. Se preferir, ele pergunta antes.
- **Isola em vez de apagar.** Ameaça encontrada vai para a *toca*, onde não consegue rodar. Restaurar ou excluir de vez é decisão sua.
- **Verifica rápido.** Cerca de 30 segundos para 9 mil arquivos nas pastas de risco, ou o computador inteiro quando quiser.
- **Não pede nada em troca.** Sem conta, sem telemetria, sem "versão pro".

## O que ele **não** faz

Antivírus costuma prometer demais. Os limites, antes de você instalar:

- **Não substitui o Microsoft Defender.** Trabalha junto, como camada a mais. Não desligue o Defender por causa dele.
- **Não detecta tudo.** Reconhece ameaças já conhecidas. Contra uma praga nova em folha, não vai acusar nada — e nenhum antivírus vai.
- **Não vigia o sistema inteiro em tempo real.** Hoje cuida da pasta Downloads; o resto é verificação sob demanda.
- **É um projeto jovem**, feito por estudantes de segurança. O código está aberto justamente para você conferir antes de confiar.

## Baixar

Pegue o `Guara-Antivirus.zip` na [página de releases](https://github.com/CauaTech/guara/releases/latest), extraia e clique duas vezes em `instalar.bat`. Não precisa de administrador.

O Windows vai mostrar um **aviso azul do SmartScreen** — isso acontece porque o programa ainda não tem certificado de assinatura digital, que é caro e o projeto ainda não comprou. Clique em "Mais informações" → "Executar assim mesmo". Se preferir não confiar na palavra de ninguém, confira o SHA-256 publicado no release ou [compile você mesmo](#compilar).

## A base não fica no seu disco

O Guará consulta a base de ameaças pela internet, então não há nada para baixar e o que entra nela vale na hora.

**E a consulta não revela quais arquivos você tem.** Em vez de perguntar *"você conhece o hash `275a021b…`?"*, o programa manda só os quatro primeiros dígitos:

```
    você tem:  275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f
    envia:     275a
    recebe:    todos os hashes da base que começam com 275a
    compara:   no seu computador, sem contar o resultado a ninguém
```

O servidor vê apenas um prefixo que corresponde a **um em cada 65.536** arquivos possíveis, e não tem como saber se houve correspondência — nem se você consultou um arquivo de verdade. É a mesma técnica que o [Have I Been Pwned](https://haveibeenpwned.com/Passwords) usa para conferir senhas vazadas.

Isso é verificável: abra o painel de rede do navegador em [guara.thecorp.com.br/base](https://guara.thecorp.com.br/base), ou leia [`ConsultaOnline.cs`](Guara.Core/ConsultaOnline.cs) — são 150 linhas.

**Sem internet, o Guará não diz que o arquivo está limpo.** Avisa que não conseguiu verificar. Afirmar que está tudo bem sobre algo nunca consultado seria pior do que não proteger.

## Em uso

![Verificação em andamento, com uma detecção](docs/imagens/tela-verificar.png)

Três formas de verificar, na tela inicial:

| | Onde olha | Quanto leva |
|---|---|---|
| **Verificação rápida** (ou clique no anel) | Downloads, Área de Trabalho, Documentos, Temp e Inicializar | ~2 min para 12 mil arquivos |
| **Verificar o computador** | todos os discos fixos | bem mais, dá para cancelar |
| **Escolher pasta…** | o que você apontar | depende |

A rápida cobre os lugares onde arquivo baixado e anexo de e-mail realmente param, que é onde está a maior parte do risco.

A varredura roda em paralelo, com um arquivo por núcleo. Faz muita diferença: o tempo é dominado pela ida e volta até a base, e esperar uma resposta de cada vez deixava a mesma verificação **11 vezes mais lenta** (medido: 3 mil arquivos em 435 s sequenciais contra 38 s em paralelo).

Se a base ficar fora do ar no meio de uma verificação, o relatório **separa** quantos arquivos ficaram sem consulta e diz que o resultado está incompleto, em vez de anunciar "tudo limpo".

Fechar a janela não encerra o programa: ele continua na bandeja, perto do relógio, vigiando. Para sair de verdade, use o menu da bandeja.

## Linha de comando

```bash
guara scan <caminho> [--quarentena] [--limite-mb N]
    Verifica um arquivo ou pasta (recursivo).
    --quarentena   isola automaticamente o que for detectado
    --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

guara quarentena listar
guara quarentena restaurar <id> [novo-destino]
guara quarentena excluir <id>
```

Códigos de saída: `0` limpo · `1` ameaças encontradas · `2` não deu para verificar ou erro de uso.

## Testar se está funcionando

Use o [arquivo EICAR](https://www.eicar.org/download-anti-malware-testfile/) — é o padrão da indústria para testar antivírus e é inofensivo. Largue na pasta Downloads com o Guará aberto: ele deve acusar em segundos e levar para a toca.

**Nunca use uma ameaça real para testar.**

## Compilar

Precisa do [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/CauaTech/guara.git
cd guara
dotnet build Guara.slnx

dotnet run --project Guara.Gui              # interface gráfica
dotnet run --project Guara.Cli -- scan C:\pasta
```

Para gerar o instalador completo: `powershell -File Setup\empacotar.ps1`.

## Como está organizado

- **`Guara.Core`** — toda a lógica, compartilhada pela interface e pela linha de comando:
  - [`CalculadoraDeHash`](Guara.Core/CalculadoraDeHash.cs) — MD5, SHA-1 e SHA-256 numa única leitura de disco (o gargalo é o disco, não a CPU)
  - [`ConsultaOnline`](Guara.Core/ConsultaOnline.cs) — consulta por prefixo, com cache
  - [`Scanner`](Guara.Core/Scanner.cs) — varredura recursiva, cancelável, que sobrevive a pastas sem permissão
  - [`Quarentena`](Guara.Core/Quarentena.cs) — isolamento reversível por XOR, com metadados em JSON
  - [`BaseBinaria`](Guara.Core/BaseBinaria.cs) e [`ConstrutorDePacote`](Guara.Core/ConstrutorDePacote.cs) — o formato `.gbase`, que guarda 16 bytes por MD5 e consulta por busca binária em arquivo mapeado em memória
- **`Guara.Gui`** — interface WPF, tema escuro, design system em `App.xaml`
- **`Guara.Cli`** — linha de comando
- **`Marca/`** — manual da marca, logos, paleta e fontes
- **`docs/`** — [como a base é montada e publicada](docs/base-de-dados.md), para quem mantém o projeto

O servidor que hospeda a base é um projeto à parte e não está aqui. A fronteira entre os dois é pequena e auditável: o programa faz um `GET` de um prefixo de quatro dígitos e compara o resultado localmente.

## Contribuir

- **Encontrou um falso positivo?** Abra uma issue com o hash do arquivo. Cada correção dessas protege todo mundo.
- **Achou uma ameaça nova?** Mande o hash em [guara.thecorp.com.br/base](https://guara.thecorp.com.br/base) — tudo passa por revisão antes de entrar na base.
- **Quer mexer no código?** Issues e pull requests são bem-vindos. O código e os comentários são em português, de propósito.

## Roadmap

- [x] Scanner por assinatura e quarentena
- [x] Interface gráfica
- [x] Base consultada online, com privacidade por prefixo
- [x] Proteção da pasta Downloads, com bandeja e notificações
- [ ] Regras YARA e heurística de PE (entropia, seções suspeitas)
- [ ] Monitoramento de pendrives
- [ ] Instalador assinado digitalmente
- [ ] Modo offline opcional, com base baixada

## Licença

[MIT](LICENSE) — use, modifique e distribua à vontade.

---

<div align="center">
<sub>Feito no Brasil. O guará-vermelho é o maior canídeo da América do Sul,<br>
e também um bicho tímido que só aparece quando precisa.</sub>
</div>
