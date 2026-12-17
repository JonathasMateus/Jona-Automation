# Jona Automation 2.0 · 17 de dezembro de 2026

Versão 2.0.0 para avaliação interna em Windows x64. Sem assinatura digital. O .NET Desktop está incluído. Não distribuir.

## Escolha um formato

- **Jona Automation.exe** abre o portátil. Mantenha esse nome e use uma pasta com permissão de escrita. As preferências ficam em JonhFlow-data ao lado do EXE.
- **Jona Automation 2.0 - Portable x64.zip** reúne o mesmo EXE e este guia. Extraia tudo antes de abrir.
- **Jona Automation - Instalador x64.msi** instala para o usuário atual e cria o atalho Jona Automation 2.0 no Menu Iniciar. A pasta padrão e a identificação do instalador são separadas da 1.1. As versões instaladas compartilham os dados históricos em %LOCALAPPDATA%\Jonh Labs\JonhFlow. Exporte suas configurações antes de alternar versões. Para um teste isolado, prefira o portátil em uma pasta nova.

Feche outras versões antes de abrir. O arquivo SHA256SUMS.txt na pasta de lançamento identifica os três pacotes.

## Mudanças desde a 1.1

- A central Bento 07 usa a marca enviada, ilustrações vetoriais, seis cartões e um layout que se ajusta à largura. Abrir uma ferramenta não inicia a automação.
- Os seis painéis têm largura inicial de 660 DIPs, cabeçalho compacto, cores por ferramenta, comandos de transporte e estado. O conteúdo pode rolar em janelas menores.
- Auto Clicker mostra ciclos e cliques estimados. Escolher posição minimiza a ferramenta e usa uma mira sobre a área de trabalho. Clique para confirmar ou pressione Esc para cancelar. A marcação não inicia a execução. Intervalo zero bloqueia a execução.
- Multi Clicker adiciona um ponto por marcação. Remarcar altera as coordenadas da linha selecionada. Aplicar confirma os campos editados. O intervalo continua regulando cada clique, inclusive dentro do mesmo ponto.
- Auto Keyboard permite capturar combinações e selecionar o modo de pressão. Mais ações e arquivos inclui espera, edição avançada e importação.
- Macro Recorder pede confirmação, oferece modo compacto e mostra a sequência gravada. Editar no Studio substitui a sequência do editor após confirmação. Evite senhas e dados confidenciais.
- Macro Studio permite agrupar etapas consecutivas, repetir grupos, alterar intervalos e executar a seleção. Abra o grupo para editar seus filhos. A edição detalhada continua em uma janela própria.
- Configurações oferece aparência, modo compacto, comportamento da janela, atalhos por ferramenta, importação e recuperação. Concluído grava os ajustes.

Por padrão F6 inicia ou para, F7 pausa ou retoma, F8 controla a gravação e Ctrl+Shift+F12 interrompe a atividade. Confira os atalhos exibidos na ferramenta. A central não registra atalhos de execução.

## Verificações desta compilação

Passaram os 20 testes principais, incluindo renderização dos módulos, atalhos, edição de pontos, cancelamento da mira com Esc e restauração da janela maximizada e sempre visível. O lote com receptor nativo passou nos oito cenários de botões, clique duplo, pressão, teclas, parada, emergência, isolamento e autodisparo. O portátil abriu offline e salvou as preferências. O MSI passou em instalação e remoção padrão e personalizada, com verificação do hash, atalho e registro.

## Aceite manual pendente

1. Em outra janela, abra um contador zerado. Marque o botão com Escolher posição. O contador deve permanecer em zero. Afaste o cursor, configure uma repetição simples e inicie. Espere exatamente um clique.
2. Cancele com botão direito e perda de foco. Verifique se as coordenadas anteriores, o foco e os atalhos foram preservados.
3. Repita com monitores à esquerda e acima, escalas de 100% e 150% e na origem. Desconecte uma tela e confira a rejeição de pontos fora da área disponível.
4. Grave dados fictícios, pause e finalize. Compare ordem, tempos e liberações no Studio. Confira foco, navegação por teclado e contraste nos dois temas em uma máquina limpa.
