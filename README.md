# Guará 🐺

Antivírus open source por assinaturas, escrito em C# (.NET 10), para Windows.

Projeto educacional criado por estudantes de segurança da informação. O Guará
escaneia arquivos e pastas calculando MD5, SHA-1 e SHA-256 em uma única leitura de
disco e comparando contra uma base local de hashes de malware. Tem interface
gráfica (WPF) e linha de comando.

## Interface gráfica

Abra o `Guara.Gui` — quatro telas: **Início** (status da proteção), **Escanear**
(com progresso e cancelamento), **Quarentena** e **Base de hashes** (importação
das listas de assinaturas).

## Linha de comando

```
guara scan <caminho> [--quarentena] [--limite-mb N]
    Escaneia um arquivo ou pasta (recursivo).
    --quarentena   neutraliza automaticamente o que for detectado
    --limite-mb N  pula arquivos maiores que N MB (padrão 512; 0 = sem limite)

guara db add <arquivo>    importa uma lista de hashes de malware
guara db info             mostra o estado da base de assinaturas

guara quarentena listar
guara quarentena restaurar <id> [novo-destino]
guara quarentena excluir <id>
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

A base fica em `%LOCALAPPDATA%\Guara\Base`; a quarentena em
`%LOCALAPPDATA%\Guara\Quarentena` (arquivos neutralizados por XOR, não executáveis).

## Compilar

```
dotnet build Guara.slnx
dotnet run --project Guara.Gui          # interface gráfica
dotnet run --project Guara.Cli -- scan C:\pasta
```

## Testar rápido

1. Crie um arquivo qualquer e pegue o hash: `Get-FileHash arquivo.txt`
2. Salve o hash numa lista: `echo <hash>,Teste.Falso > hashes.txt`
3. `guara db add hashes.txt` e `guara scan <pasta> --quarentena`

## Arquitetura

- **Guara.Core** — biblioteca com toda a lógica, compartilhada por GUI e CLI:
  - `CalculadoraDeHash` — MD5/SHA-1/SHA-256 em uma passada
  - `BaseDeAssinaturas` — carrega listas de hashes, consulta em O(1)
  - `Scanner` — varredura recursiva com cancelamento, resistente a pastas inacessíveis
  - `Quarentena` — neutralização reversível (XOR) com metadados em JSON
- **Guara.Gui** — interface gráfica WPF (tema escuro, design system em `App.xaml`)
- **Guara.Cli** — interface de linha de comando

## Roadmap

- [x] Fase 1 — scanner por assinatura + quarentena (MVP)
- [x] Interface gráfica (WPF)
- [ ] Fase 2 — regras YARA e heurística de PE (entropia, seções suspeitas)
- [ ] Fase 3 — proteção em tempo real (monitoramento de Downloads/pendrives)
- [ ] Fase 4 — atualizador automático da base e instalador

## Licença

MIT — veja [LICENSE](LICENSE).
