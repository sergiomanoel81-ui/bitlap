# Teste de notebook usado

Kit portátil para avaliar um notebook com Windows antes de comprar. Não instala nada, não altera configurações e não envia dados.

## Como usar

1. Baixe o **[TesteNotebook.exe](https://github.com/sergiomanoel81-ui/teste-notebook/releases/latest/download/TesteNotebook.exe)**. É um arquivo só, sem instalação. Se o navegador bloquear, baixe o **[TesteNotebook.zip](https://github.com/sergiomanoel81-ui/teste-notebook/releases/latest/download/TesteNotebook.zip)** e extraia.
2. Abra e aceite o pedido de administrador. Como o programa não tem assinatura digital, o Windows pode avisar: **Mais informações > Executar assim mesmo**.
3. Aguarde o diagnóstico. A tela de testes abre no navegador (use Edge ou Chrome).
4. Faça os testes de cada aba e salve o PDF na aba **Resultado**.
5. Ao terminar, apague o programa e o arquivo `teste_....html` criado ao lado dele. O relatório contém o número de série do notebook.

**Se o Windows bloquear o exe:** use **Code > Download ZIP**, escolha **Extrair Tudo** e abra o `INICIAR.bat`.

Para gerar o exe a partir do código, rode `compilar.ps1`.
## O que testa

- **Automático:** modelo, processador, RAM, SSD, bateria, bloqueios corporativos, senha da BIOS (HP), ativação do Windows, falhas recentes e estresse.
- **Com você:** teclado ABNT2 tecla por tecla, tela, touchpad, som, microfone, câmera, carregador e checklist físico.

## Outro notebook

O padrão é HP ProBook 440 G9, i5-1235U, 8 GB, 256 GB. Para comparar com outro anúncio, mude os valores no início do `coleta.ps1`.