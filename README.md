# BitLap

Programas portáteis para avaliar um computador usado com Windows antes de comprar. Um arquivo só, com janela própria. Não instalam nada, não alteram configurações e não enviam dados.

| Vai comprar | Baixe |
|---|---|
| **Notebook** | [BitLap.zip](https://github.com/sergiomanoel81-ui/bitlap/releases/latest/download/BitLap.zip) ou [BitLap.exe](https://github.com/sergiomanoel81-ui/bitlap/releases/latest/download/BitLap.exe) |
| **PC desktop** | [BitLapPC.zip](https://github.com/sergiomanoel81-ui/bitlap/releases/latest/download/BitLapPC.zip) ou [BitLapPC.exe](https://github.com/sergiomanoel81-ui/bitlap/releases/latest/download/BitLapPC.exe) |

## Como usar

1. No ZIP, clique com o botão direito e escolha **Extrair Tudo**.
2. Abra o programa e aceite o pedido de administrador. Como ele não tem assinatura digital, o Windows pode avisar: **Mais informações > Executar assim mesmo**.
3. Vá testando: o que funciona fica verde sozinho. Clique só se vir um defeito.
4. Em **Resultado**, salve o relatório se quiser. Ele contém o número de série do computador.

## Notebook (BitLap)

- **Teclado:** cada tecla fica verde ao ser apertada, inclusive Windows, Alt+Tab e PrtSc. Teclado numérico opcional.
- **Tela, touchpad, alto-falantes, microfone e câmera.**
- **Portas e carregador:** percebe sozinho o que foi conectado.
- **Hardware, em segundo plano:** mostra modelo, processador, RAM e SSD; avalia bateria, desgaste, bloqueios de empresa, senha da BIOS (HP), falhas recentes e estresse.

## PC desktop (BitLapPC)

- **Placa de vídeo:** mostra qual está instalada de verdade. Se disser ser RTX 5060, confere chip, núcleos e memória para pegar falsificação.
- **Teste pesado (5 ou 15 minutos):** confere a memória de vídeo e a RAM, depois força a placa sozinha e a placa junto com o processador, para exigir da fonte. Acompanha temperatura, consumo e velocidade e compara a imagem pixel a pixel para achar artefatos.
- **Se o PC desligar no meio,** abra o programa de novo: ele diz em que etapa, temperatura e consumo parou.
- **Monitor:** testa os Hz máximos por 10 segundos, mede o valor real e procura pontos mortos.
- **Som, USB, rede, hardware e checklist do gabinete.**

A temperatura do processador não aparece, porque o Windows não a informa sem instalar um driver. O teste para sozinho se a placa de vídeo chegar a 95 °C. Temperatura e consumo funcionam em placas NVIDIA e AMD.

## Quando o vendedor testa e manda o resultado

1. Passe a ele o link e um código qualquer inventado na hora.
2. Ele roda os testes e, em **Resultado**, digita o código e clica em **Gerar arquivo criptografado**.
3. Ele manda o arquivo `.bitlap`, que leva resultados, leituras e números de série das peças. Nada é enviado sozinho.
4. O comprador abre com `abrir-laudo.ps1 arquivo.bitlap -Codigo CODIGO`. No dia da compra, gere outro no mesmo PC e use `-Comparar` para ver se as peças são as mesmas.

O programa publicado aqui fecha os arquivos com a chave do autor, e só ele consegue abrir. Para usar a sua, rode `abrir-laudo.ps1 -CriarChave` e compile.

O selo acusa qualquer edição no arquivo. Ele não impede que alguém com conhecimento recompile o código e crie um laudo falso, nem que rode em outro PC. Por isso, confira pessoalmente antes de pagar.
## Se o Windows bloquear o exe

Para notebook há uma versão mais simples, que usa o navegador: **Code > Download ZIP**, **Extrair Tudo** e abra o `INICIAR.bat`.

## Compilar

`compilar.ps1` gera os programas e os ZIPs com o compilador que já vem no Windows.
