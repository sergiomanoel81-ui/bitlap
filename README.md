# Teste de notebook usado

Kit portátil para avaliar um notebook com Windows antes de comprar. Não instala nada, não altera configurações e não envia dados.

## Como usar

1. Clique em **Code > Download ZIP**.
2. Clique com o botão direito no ZIP e escolha **Extrair Tudo**.
3. Abra o `INICIAR.bat` e aceite o pedido de administrador. Se o Windows mostrar um aviso, use **Mais informações > Executar assim mesmo**.
4. Aguarde o diagnóstico. A tela de testes abre no navegador (use Edge ou Chrome).
5. Faça os testes de cada aba e salve o PDF na aba **Resultado**.
6. Ao terminar, apague a pasta e o ZIP. O relatório contém o número de série do notebook.

## O que testa

- **Automático:** modelo, processador, RAM, SSD, bateria, bloqueios corporativos, senha da BIOS (HP), ativação do Windows, falhas recentes e estresse.
- **Com você:** teclado ABNT2 tecla por tecla, tela, touchpad, som, microfone, câmera, carregador e checklist físico.

## Outro notebook

O padrão é HP ProBook 440 G9, i5-1235U, 8 GB, 256 GB. Para comparar com outro anúncio, mude os valores no início do `coleta.ps1`.