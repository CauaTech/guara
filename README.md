# Guará 🐺

Antivírus gratuito e de código aberto para Windows, escrito em C# (.NET 10).

Projeto criado por estudantes de segurança da informação. O Guará calcula MD5,
SHA-1 e SHA-256 de cada arquivo numa única leitura de disco e consulta uma base
pública de ameaças conhecidas. Tem interface gráfica (WPF) e linha de comando.

**O que ele não é:** não substitui o Microsoft Defender — trabalha junto, como
uma camada a mais. E não detecta tudo: reconhece o que já é conhecido, então
contra uma praga nova em folha ele não vai acusar nada. É um projeto jovem; o
código está aberto justamente para você conferir antes de confiar.

## A base fica no servidor, não no seu disco

O programa consulta a base pela internet, então o que entra lá vale na hora,
sem ninguém baixar pacote nenhum.

**A consulta não revela quais arquivos você tem.** Em vez de perguntar "você
conhece o hash `275a021b…`?", o Guará manda só os quatro primeiros dígitos
(`275a`), recebe de volta todos os hashes da base que começam assim e faz a
comparação final no seu computador. O servidor vê apenas um prefixo que
corresponde a um em cada 65.536 arquivos possíveis, e não tem como saber se
houve correspondência. É a mesma ideia que o [Have I Been Pwned](https://haveibeenpwned.com/Passwords)
usa para conferir senhas vazadas — e você pode auditar isso em
[`ConsultaOnline.cs`](Guara.Core/ConsultaOnline.cs).

Sem internet o Guará **não** diz que o arquivo está limpo: avisa que não
conseguiu verificar. Afirmar que está tudo bem sobre um arquivo nunca
consultado seria pior do que não verificar.

O código do servidor que hospeda a base não faz parte deste repositório.

## Interface gráfica

Abra o `Guara.Gui` — quatro telas: **Início** (status da proteção e conexão com
a base), **Verificar** (com progresso e cancelamento), **Toca** (quarentena) e
**Apoiar**.

Três formas de verificar, na tela Início:

| | O que olha | Quanto leva |
|---|---|---|
| **Verificação rápida** (ou clique no anel) | Downloads, Área de Trabalho, Documentos, Temp e Inicializar | ~30 s para 9 mil arquivos |
| **Verificar o computador** | todos os discos fixos | horas, dá para cancelar |
| **Escolher pasta…** | o que você apontar | depende |

A rápida cobre os lugares onde arquivo baixado e anexo de e-mail realmente
param, que é onde está a maior parte do risco.

Quando a base não responde no meio de uma verificação, o Guará **não** conta
aqueles arquivos como limpos: o relatório separa quantos ficaram sem consulta e
diz que o resultado está incompleto.

### Proteção de Downloads

O Guará vigia a pasta Downloads: quando chega um arquivo de tipo arriscado
(executável, script, instalador, imagem de disco ou arquivo compactado), ele é
verificado contra a base assim que o download termina. Ameaça encontrada vai
direto para a toca (quarentena) e uma notificação avisa no canto da tela.

- Liga/desliga no card "Proteção de Downloads" da tela Início ou no menu da
  bandeja. Há também o modo **perguntar antes**, em que o Guará pergunta em uma
  notificação se deve verificar cada arquivo que chegar.
- Com a vigilância ligada, fechar a janela esconde o Guará na **bandeja** (perto
  do relógio) em vez de encerrar — os ícones mudam de estado: protegido, alerta
  (item novo na toca) e pausado. Para encerrar de verdade: menu da bandeja →
  "Sair do Guará".
- Arquivo restaurado da toca não é verificado de novo na chegada (senão voltaria
  para a toca).

## Linha de comando

```
guara scan <caminho> [--quarentena] [--limite-mb N]
    Escaneia um arquivo ou pasta (recursivo).
    --quarentena   neutraliza automaticamente o que for detectado
    --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

guara quarentena listar
guara quarentena restaurar <id> [novo-destino]
guara quarentena excluir <id>
```

Códigos de saída: `0` = limpo, `1` = ameaças encontradas, `2` = não deu para
verificar (sem base para comparar) ou erro de uso.

Os comandos `guara db …` são ferramenta de quem **publica** a base, não de quem
usa o antivírus — estão descritos na seção dos pacotes, mais abaixo.

## Base online: ninguém precisa baixar nada

Por padrão o Guará consulta a base pela internet, então o que for aprovado no
servidor passa a valer na hora, sem o usuário baixar pacote nenhum.

A consulta **não entrega quais arquivos existem no computador**. Em vez de
perguntar "você conhece o hash `275a021b…`?", o programa manda só os quatro
primeiros dígitos (`275a`), recebe todos os hashes da base que começam assim e
faz a comparação final localmente. O servidor vê apenas o prefixo — que
corresponde a um em cada 65.536 arquivos possíveis — e não tem como saber se
houve correspondência, nem se o prefixo veio de um arquivo real. É a mesma
ideia que o Have I Been Pwned usa para conferir senhas vazadas.

Não existe base instalada: o aplicativo é inteiramente online. Sem conexão ele
**não** diz que o arquivo está limpo — avisa que não conseguiu verificar, tanto
na tela inicial quanto na notificação de download. Mentir sobre isso seria pior
do que não proteger.

Liga e desliga em **Início → Consultar a base pela internet**. O endereço do
servidor fica em `%LOCALAPPDATA%\Guará\config.json`, e a linha de comando usa o
mesmo arquivo (ou a variável `GUARA_SERVIDOR`).

## Pacotes de base (.gbase) — para quem publica

Esta parte é a ferramenta de bastidor de quem mantém o projeto: transformar
amostras e listas enormes no pacote que vai para o servidor. Quem usa o
antivírus não precisa de nada disso.

Listas de hashes em texto são pesadas: um MD5 ocupa 33 bytes em texto e passa de
120 bytes quando carregado num dicionário — 70 milhões de hashes pediriam mais de
8 GB de RAM. O pacote `.gbase` resolve isso: cada MD5 ocupa 16 bytes em disco, os
blocos ficam ordenados e a consulta é busca binária no arquivo mapeado em memória,
sem carregar a base no processo. É o formato que o servidor importa e republica.

```
guara db compilar <saida.gbase> <rótulo> <listas...>
    Junta listas (.txt/.csv/.md5/.zip ou pastas), ordena, remove repetidos
    e grava o pacote. Aguenta entradas maiores que a memória.

guara db indexar <pasta-de-amostras> <saida.gbase> <rótulo> [--paralelo N]
    Varre uma pasta de amostras de malware (torrents do VirusShare, por
    exemplo) e gera o pacote com MD5, SHA-1 e SHA-256 de cada arquivo.

guara db instalar <pacote.gbase>
    Confere o pacote e o deixa em %LOCALAPPDATA%\Guará\Base.
```

O pacote pronto é então carregado no servidor da base, e a partir daí todo
mundo já enxerga as assinaturas novas, sem baixar nada.

### Indexando amostras com segurança

A pasta de amostras contém malware real. Antes de rodar `db indexar`:

- Trabalhe numa máquina isolada ou numa VM, e nunca execute nada de lá.
- Exclua a pasta da verificação em tempo real do antivírus do sistema — senão
  ele apaga as amostras enquanto o Guará as lê (o relatório conta esses erros).
- Não deixe nenhum arquivo legítimo na pasta: o hash dele entraria na base e
  viraria falso positivo para todos os usuários.

O indexador já pula arquivos vazios por conta própria, porque indexar o hash de
um arquivo de 0 byte marcaria como ameaça todo arquivo vazio do computador de
quem usa o Guará.

Medido com 20 milhões de hashes (4 listas, 648 MB de texto):

| | texto em dicionário | pacote .gbase |
|---|---|---|
| Tamanho | 648 MB | 262 MB |
| RAM na consulta | ~2 GB | 1,5 MB |
| Consultas por segundo | — | ~307 mil |
| Compilação | — | 17 s |

O rótulo é o nome reportado na detecção (ex.: `VirusShare`): guardar o nome de
cada ameaça individualmente custaria mais espaço que os próprios hashes.

## Formato da base de hashes

Um hash por linha (MD5, SHA-1 ou SHA-256 — identificado pelo comprimento),
opcionalmente seguido do nome da ameaça. Linhas com `#` são comentário:

```
# exemplo
44d88612fea8a8f36de82e1278abb02f,Eicar.Test
275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f,Eicar.Test
```

A base fica em `%LOCALAPPDATA%\Guara\Base`; a quarentena em
`%LOCALAPPDATA%\Guara\Quarentena` (arquivos neutralizados por XOR, não executáveis).

## Compilar

```
dotnet build Guara.slnx
dotnet run --project Guara.Gui          # interface gráfica
dotnet run --project Guara.Cli -- scan C:\pasta
```

## Testar rápido

Use o [arquivo EICAR](https://www.eicar.org/download-anti-malware-testfile/) —
é o padrão da indústria para testar antivírus e é totalmente inofensivo. Ele já
está na base, então:

1. Crie o arquivo EICAR numa pasta qualquer
2. `guara scan <pasta>` — ou largue o arquivo em Downloads com o programa aberto

O Guará deve acusar e levar para a toca. Nunca use uma ameaça real para testar.

## Arquitetura

- **Guara.Core** — biblioteca com toda a lógica, compartilhada por GUI e CLI:
  - `CalculadoraDeHash` — MD5/SHA-1/SHA-256 em uma passada
  - `BaseDeAssinaturas` — listas em texto (dicionário) e pacotes `.gbase`
  - `ConsultaOnline` — consulta a base do servidor por prefixo, sem revelar o arquivo
  - `ConstrutorDePacote` — monta o pacote com ordenação externa (aguenta mais que a RAM)
  - `CompiladorDeBase` — listas de hashes em texto → pacote
  - `IndexadorDeAmostras` — pasta de amostras → pacote (hashes em paralelo)
  - `BaseBinaria` — consulta ao pacote por busca binária em arquivo mapeado
  - `Scanner` — varredura recursiva com cancelamento, resistente a pastas inacessíveis
  - `Quarentena` — neutralização reversível (XOR) com metadados em JSON
- **Guara.Gui** — interface gráfica WPF (tema escuro, design system em `App.xaml`)
- **Guara.Cli** — interface de linha de comando

O servidor que hospeda a base é um projeto separado e não está aqui. A
fronteira entre os dois é pequena e auditável: o programa só faz um `GET` de
um prefixo de quatro dígitos e compara o resultado localmente.

## Roadmap

- [x] Fase 1 — scanner por assinatura + quarentena (MVP)
- [x] Interface gráfica (WPF)
- [x] Base consultada online, com privacidade por prefixo
- [x] Proteção de Downloads (automática ou "perguntar antes", bandeja e notificações)
- [ ] Fase 2 — regras YARA e heurística de PE (entropia, seções suspeitas)
- [ ] Monitoramento de pendrives
- [ ] Instalador assinado digitalmente
- [ ] Modo offline opcional, com base baixada

## Licença

MIT — veja [LICENSE](LICENSE).
