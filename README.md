# Teste de notebook usado

Programa portátil para avaliar um notebook com Windows antes de comprar. Um arquivo só, com janela própria. Não instala nada, não altera configurações e não envia dados.

## Como usar

1. Baixe o **[TesteNotebook.zip](https://github.com/sergiomanoel81-ui/teste-notebook/releases/latest/download/TesteNotebook.zip)**, clique nele com o botão direito e escolha **Extrair Tudo**. Se preferir, baixe direto o [TesteNotebook.exe](https://github.com/sergiomanoel81-ui/teste-notebook/releases/latest/download/TesteNotebook.exe).
2. Abra o `TesteNotebook.exe` e aceite o pedido de administrador. Como ele não tem assinatura digital, o Windows pode avisar: **Mais informações > Executar assim mesmo**.
3. Vá testando: o que funciona fica verde sozinho. Clique só se vir um defeito.
4. Em **Resultado**, salve o relatório se quiser. Ele contém o número de série do notebook.

## O que testa

- **Teclado:** cada tecla fica verde ao ser apertada, inclusive Windows, Alt+Tab e PrtSc.
- **Tela, touchpad, alto-falantes, microfone e câmera.**
- **Portas e carregador:** percebe sozinho o que foi conectado.
- **Hardware, em segundo plano:** mostra modelo, processador, RAM e SSD; avalia bateria, desgaste, bloqueios de empresa, senha da BIOS (HP), falhas recentes e estresse.

## Se o Windows bloquear o exe

Há uma versão mais simples, que usa o navegador: **Code > Download ZIP**, **Extrair Tudo** e abra o `INICIAR.bat`.

## Compilar

`compilar.ps1` gera o exe e o ZIP com o compilador que já vem no Windows.