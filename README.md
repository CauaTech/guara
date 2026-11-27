# Sentinela

Antivírus open source por assinaturas, escrito em C# (.NET 10), para Windows.

Projeto educacional criado por estudantes de segurança da informação. O Sentinela
escaneia arquivos e pastas calculando MD5, SHA-1 e SHA-256 em uma única leitura de
disco e comparando contra uma base local de hashes de malware.

## Como usar

```
sentinela scan <caminho> [--quarentena] [--limite-mb N]
    Escaneia um arquivo ou pasta (recursivo).
    --quarentena   neutraliza automaticamente o que for detectado
    --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

sentinela db add <arquivo>    importa uma lista de hashes de malware
sentinela db info             mostra o estado da base de assinaturas

sentinela quarentena listar
sentinela quarentena restaurar <id> [novo-destino]
sentinela quarentena excluir <id>
```

Códigos de saída: `0` = limpo, `1` = ameaças encontradas, `2` = erro de uso.

## Formato da base de hashes

Um hash por linha (MD5, SHA-1 ou SHA-256 — identificado pelo comprimento),
opcionalmente seguido do nome da ameaça. Linhas com `#` são comentário:

```
# exemplo
44d88612fea8a8f36de82e1278abb02f,Eicar.Test
275a021bbfb6489e54d471899f7db9d1663fc695ec2fe2a2c4538aabf651fd0f,Eicar.Test
```

A base fica em `%LOCALAPPDATA%\Sentinela\Base`; a quarentena em
`%LOCALAPPDATA%\Sentinela\Quarentena` (arquivos neutralizados por XOR, não executáveis).

## Compilar

```
dotnet build Sentinela.slnx
dotnet run --project Sentinela.Cli -- scan C:\pasta
```

## Testar rápido

1. Crie um arquivo qualquer e pegue o hash: `Get-FileHash arquivo.txt`
2. Salve o hash numa lista: `echo <hash>,Teste.Falso > hashes.txt`
3. `sentinela db add hashes.txt` e `sentinela scan <pasta> --quarentena`

## Arquitetura

- **Sentinela.Core** — biblioteca com toda a lógica (pode ser reusada numa GUI):
  - `CalculadoraDeHash` — MD5/SHA-1/SHA-256 em uma passada
  - `BaseDeAssinaturas` — carrega listas de hashes, consulta em O(1)
  - `Scanner` — varredura recursiva resistente a pastas inacessíveis
  - `Quarentena` — neutralização reversível (XOR) com metadados em JSON
- **Sentinela.Cli** — interface de linha de comando

## Roadmap

- [x] Fase 1 — scanner por assinatura + quarentena (MVP)
- [ ] Fase 2 — regras YARA e heurística de PE (entropia, seções suspeitas)
- [ ] Fase 3 — proteção em tempo real (monitoramento de Downloads/pendrives)
- [ ] Fase 4 — interface gráfica e atualizador automático da base

## Licença

MIT — veja [LICENSE](LICENSE).
