# Como a base de ameaças é montada

Este documento é para quem **mantém** o projeto. Quem usa o Guará não precisa
de nada disto: o programa consulta a base pela internet e não há o que baixar
nem configurar.

## O problema: hashes em texto não cabem

Uma lista de hashes em texto gasta 33 bytes por MD5. Carregada num dicionário,
cada entrada passa de 120 bytes — 70 milhões de hashes pediriam mais de 8 GB de
RAM e simplesmente não rodariam na máquina de ninguém.

O pacote `.gbase` resolve isso: cada MD5 ocupa **16 bytes em disco** (o tamanho
exato do hash, sem overhead), os blocos ficam ordenados e a consulta é busca
binária direto no arquivo mapeado em memória. O processo não carrega a base; o
sistema operacional pagina só as páginas que a busca toca.

Medido com 20 milhões de hashes (4 listas, 648 MB de texto):

| | texto em dicionário | pacote `.gbase` |
|---|---|---|
| Tamanho | 648 MB | 262 MB |
| RAM na consulta | ~2 GB | 1,5 MB |
| Consultas por segundo | — | ~307 mil |
| Tempo de compilação | — | 17 s |

Para comparação, o mesmo conteúdo em SQLite (com chave primária sem rowid,
inserção ordenada e `VACUUM`) ficou 32% maior e 17 vezes mais lento na consulta.
SQLite continua sendo a escolha certa no **servidor**, onde é preciso saber de
onde veio cada hash e gerar versões — mas não no formato que os clientes usam.

## Os comandos

```bash
guara db compilar <saida.gbase> <rótulo> <listas...>
    Junta listas (.txt/.csv/.md5/.zip ou pastas inteiras), ordena, remove
    repetidos e grava o pacote. Aguenta entradas maiores que a memória:
    ordena em blocos e intercala em disco.

guara db indexar <pasta-de-amostras> <saida.gbase> <rótulo> [--paralelo N]
    Varre uma pasta de amostras de malware e gera o pacote com MD5, SHA-1 e
    SHA-256 de cada arquivo, calculados em paralelo.

guara db instalar <pacote.gbase>
    Confere o pacote e o deixa em %LOCALAPPDATA%\Guará\Base.
```

O **rótulo** é o nome reportado na detecção (por exemplo `VirusShare`). É um
nome por pacote, e não por hash, porque guardar o nome de cada ameaça
individualmente custaria mais espaço que os próprios hashes.

## Formato das listas de entrada

Um hash por linha — MD5, SHA-1 ou SHA-256, identificado pelo comprimento —
opcionalmente seguido do nome da ameaça. Linhas começando com `#` são
comentário:

```
# exemplo
44d88612fea8a8f36de82e1278abb02f,Eicar.Test
275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f,Eicar.Test
```

Fontes públicas que funcionam direto:

- **[VirusShare](https://virusshare.com/hashes)** — listas de MD5, uma por
  arquivo `VirusShare_000NN.md5`, com 131 mil hashes cada.
- **[MalwareBazaar](https://bazaar.abuse.ch/export/)** — exportações de SHA-256
  em CSV, licença CC0 (pode redistribuir).

## Indexando amostras com segurança

A pasta de amostras contém **malware real**. Antes de rodar `db indexar`:

- Trabalhe numa máquina isolada ou numa VM, e nunca execute nada de lá.
- Exclua a pasta da verificação em tempo real do antivírus do sistema — senão
  ele apaga as amostras enquanto o Guará as lê. O relatório conta esses erros,
  mas o estrago já aconteceu.
- **Não deixe nenhum arquivo legítimo na pasta.** O hash dele entraria na base
  e viraria falso positivo para todos os usuários.

O indexador pula arquivos vazios por conta própria: indexar o hash de um
arquivo de 0 byte marcaria como ameaça todo arquivo vazio do computador de
quem usa o Guará.

## A trava contra envenenamento

A base recebe hashes enviados pela comunidade, e isso cria um risco óbvio:
alguém envia o hash do `explorer.exe` e o Guará passa a quarentenar o Windows
de todo mundo. Três camadas impedem isso:

1. **Nada entra sem aprovação.** O envio cai numa fila de moderação.
2. **Allowlist.** Hashes de software legítimo conhecido nunca entram, mesmo que
   sejam aprovados por engano — a verificação é refeita na hora de inserir. A
   [NSRL do NIST](https://www.nist.gov/itl/ssd/software-quality-group/national-software-reference-library-nsrl)
   é gratuita e serve exatamente para isso.
3. **Limite por IP** nos envios.

Na dúvida ao moderar, **recuse**. Um falso positivo chega a todos os usuários
na mesma hora, e é muito mais caro de desfazer do que uma detecção que demorou
um dia a mais para entrar.
