# Textos da interface · Guará Antivírus

Biblioteca de mensagens prontas para o programa. Copie e cole. Se precisar de um texto que não está aqui, siga as regras abaixo.

## Regras

1. **Diga o que aconteceu, o que o Guará já fez e o que a pessoa pode fazer.** Nessa ordem.
2. **Sem medo.** Nada de “PERIGO”, “seu PC está em risco”, ponto de exclamação em alerta ou contagem regressiva.
3. **Primeira pessoa para o programa.** “Não consegui atualizar” em vez de “Ocorreu um erro na atualização”.
4. **Botão diz a ação.** “Restaurar arquivo”, não “OK” ou “Sim”.
5. **Código de erro vai para o detalhe**, nunca no título.
6. **Toca = quarentena.** Na primeira vez em cada tela, escreva “toca (quarentena)”.

## Vocabulário

| Use | Evite |
|---|---|
| ameaça encontrada | vírus detectado, infectado |
| levado para a toca | deletado, eliminado |
| pode ser engano | falso positivo (só em tela técnica) |
| proteção pausada | proteção desativada!!! |
| verificar | escanear, varrer |
| base de ameaças | definições, assinaturas |

---

## Tela inicial · estados

| Estado | Título | Linha de apoio | Botão principal |
|---|---|---|---|
| Protegido | Seu PC está protegido | Última verificação: hoje, 08:42 · base atualizada há 12 min | Verificação rápida |
| Atenção | 1 arquivo precisa da sua decisão | Ele está isolado na toca e não pode fazer nada enquanto isso. | Ver arquivo |
| Pausado | A proteção está pausada | Você pausou às 14:10. Ela volta sozinha às 15:10. | Ligar agora |
| Base antiga | A base de ameaças está desatualizada | Última atualização há 6 dias. Conecte à internet para eu buscar as novas. | Atualizar agora |

## Verificação

- **Em andamento:** `Verificando… 38.201 de 148.392 arquivos` · subtítulo: `Pode continuar usando o PC normalmente.`
- **Terminou, nada encontrado:** `Tudo limpo. Verifiquei 148.392 arquivos em 4 min 12 s.`
- **Terminou, com ameaça:** `Encontrei 1 ameaça e levei para a toca. Nada foi apagado.` · botão: `Ver o que encontrei`
- **Cancelada:** `Verificação interrompida. O que já foi verificado continua valendo.`

## Toca (quarentena)

- **Vazia:** `A toca está vazia. Quando eu isolar algum arquivo, ele aparece aqui.`
- **Item:** `setup_crack.exe · Trojan.Win32.Agent · encontrado em Downloads em 27/11, 08:42`
- **Restaurar, confirmação:** título `Restaurar setup_crack.exe?` · texto `Ele volta para Downloads e poderá rodar de novo. Só restaure se você tem certeza de que o arquivo é seguro.` · botões `Restaurar mesmo assim` / `Manter na toca`
- **Apagar, confirmação:** título `Apagar setup_crack.exe de vez?` · texto `Não dá para desfazer.` · botões `Apagar` / `Cancelar`

## Notificações

| Quando | Título | Texto | Botões |
|---|---|---|---|
| Ameaça por hash | Ameaça levada para a toca | setup_crack.exe tentou se instalar escondido. Ele está isolado e nada foi apagado. | Ver detalhes · Restaurar |
| Suspeita por comportamento | Pode ser engano | planilha_macro.xlsm está criando muitos arquivos rápido. Bloqueei por enquanto. Você reconhece esse arquivo? | Manter bloqueado · É meu, liberar |
| Pendrive conectado | Pendrive verificado | KINGSTON (E:) está limpo. | (nenhum, some sozinho) |
| Apoio, 1x por mês | 63 pessoas mantêm o Guará este mês | Ele continua grátis para você. Se puder ajudar com qualquer valor, isso paga os servidores da base. | Quero apoiar · Agora não |

Atualização da base **não** gera notificação. Vai só para o Histórico.

## Erros

- **Sem internet:** `Não consegui atualizar a base porque estou sem internet. Tento de novo em 10 minutos.`
- **Sem permissão:** `Não consegui verificar C:\Pasta porque o Windows bloqueou o acesso. Abra o Guará como administrador para incluir essa pasta.`
- **Arquivo em uso:** `Não consegui mover relatorio.exe para a toca porque ele está aberto. Feche o programa que está usando o arquivo ou reinicie o PC.`
- **Pacote de atualização com assinatura inválida:** `Recusei uma atualização porque a assinatura digital não confere. Sua proteção continua com a base anterior.` · detalhe: código e hash do pacote.

## Instalador

- **Boas-vindas:** `O Guará é um antivírus gratuito e de código aberto. Ele não mostra anúncios, não vende seus dados e não tem versão paga.`
- **Opção de estatísticas (desligada por padrão):** `Enviar estatísticas anônimas de detecção. Ajuda a melhorar a base, sem nome de arquivo nem dado pessoal.`
- **Fim:** `Tudo pronto. O Guará vai começar a vigiar assim que você fechar esta janela.`

## Desinstalador

Sem chantagem. Nada de “Tem certeza? Seu PC ficará DESPROTEGIDO!”.

- `Desinstalar o Guará? O Microsoft Defender volta a cuidar do seu PC automaticamente.`
- Após desinstalar (opcional): `Se quiser, conte por que saiu. Leva 20 segundos.` · botões `Contar` / `Fechar`

## Tela Sobre

`Guará Antivírus 1.0 · base v2026.11.27`
`Código aberto sob a licença [definir licença]. Feito no Brasil por pesquisadores e mantido por 63 apoiadores este mês.`
`[Lista de apoiadores da faixa Faro e acima]`
