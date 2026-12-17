# Manual de utilização

## Primeira execução

Abra a central e escolha uma ferramenta. Para automações com posição atual ou teclado, prepare o aplicativo de destino e use F6 com ele em primeiro plano. Também é possível iniciar pelo botão **Iniciar** com um atraso inicial que dê tempo para trocar de janela. O JonhFlow protege seus próprios controles contra entradas produzidas pelo motor.

**Voltar ao JonhFlow** devolve o controle à central. Se houver atividade, confirme a interrupção. Fechar uma janela de ferramenta pelo X tem o mesmo efeito. As alterações válidas são salvas automaticamente. A reabertura sempre começa em estado inativo.

## Atalhos padrão

| Combinação | Ação |
| --- | --- |
| F6 | Alternar início e parada da reprodução |
| F7 | Pausar e continuar a atividade |
| F8 | Iniciar e finalizar uma gravação no Macro Recorder |
| Ctrl + Shift + F12 | Parar imediatamente a reprodução ou finalizar a gravação |

Em **Configurações → Atalhos globais**, escolha primeiro a ferramenta, clique na combinação e pressione o novo atalho. A captura aceita modificadores. Use o botão **Cancelar** para sair sem alterar. Um conflito impede a ativação dos atalhos da ferramenta inteira. Escolha outra combinação e reabra a ferramenta. A central deixa os atalhos livres.

Uma sequência pode incluir as próprias teclas de controle. Durante a reprodução de teclado, o JonhFlow distingue eventos físicos dos eventos injetados. Uma ação F6 pode chegar ao aplicativo de destino enquanto um F6 físico continua controlando a execução.

## Auto Clicker

1. Defina horas, minutos, segundos e milissegundos. Escolha o botão e o tipo de clique.
2. Para um ponto fixo, use **Capturar posição** e clique na tela. **Esc** cancela a captura. Para acompanhar o cursor, desmarque **Coordenadas fixas**.
3. Escolha repetição contínua, por quantidade ou por duração. A quantidade conta ciclos. No modo duplo, cada ciclo completo envia dois cliques. Em **Manter pressionado**, defina a duração de cada pressionamento.
4. Inicie pelo botão ou pelo atalho. O contador registra cliques enviados. O CPS configurado deriva do intervalo e do tipo de clique. O CPS medido divide os cliques enviados pelo tempo de execução, descontando as pausas.

## Multi Clicker

Use **Gravar pontos**, clique em vários locais e pressione **Enter** para concluir. **Esc** descarta a captura atual. **Adicionar** abre um ponto individual. Ajuste as coordenadas, o botão, a quantidade de cliques, o tempo de pressionamento e o intervalo de cada ponto. O intervalo determina a distância temporal entre os inícios dos cliques, respeitando o tempo de pressionamento.

Edite por duplo clique ou por **Editar**. Use as setas ou arraste linhas para reordenar. **Duplicar** cria uma cópia independente. **Importar** e **Exportar** trabalham com JSON. **Salvar perfil** e **Abrir perfil** usam o mesmo formato e abrem inicialmente a pasta de perfis da ferramenta.

## Auto Keyboard

Adicione uma **Combinação**, escolha **Capturar pelo teclado** e pressione as teclas desejadas. O motor pressiona os modificadores na ordem exibida e os solta em ordem inversa. Use **Pressionar tecla** e **Soltar tecla** em linhas separadas para manter uma tecla através de outras ações. Uma combinação tem duração de pressionamento própria. Uma **Espera** usa o intervalo indicado em milissegundos.

Configure a repetição e, se necessário, o atraso para trocar de janela. Pausar libera as entradas mantidas pelo motor. Continuar reaplica as entradas que ele mantinha quando entrou em pausa. Parar libera as entradas e encerra a sequência.

## Macro Recorder

Clique em **Gravar** ou pressione F8. Confirme o início da nova gravação. Evite digitar senhas ou informações confidenciais durante a captura. O indicador **Gravando** fica visível em uma janela sempre no topo. **Modo compacto** reduz a janela. Durante uma gravação, minimizar restaura a janela para manter o indicador visível.

Movimentos, botões, roda e teclas de outras janelas entram na sequência. F7 pausa e continua. A pausa remove os hooks e exclui o período pausado da gravação. F8 finaliza e substitui a sequência anterior. A parada emergencial também preserva os eventos já coletados.

Use **Reproduzir**, escolha a velocidade ou salve a macro. **Exportar para o Studio** cria um projeto que pode ser aberto na outra ferramenta. Também é possível importar uma gravação diretamente no Studio. A gravação e suas cópias de recuperação ficam em arquivos locais legíveis.

## Macro Studio

Escolha um tipo de ação e clique em **Adicionar**. A coluna **Tempo** mostra o início previsto da ação no nível atual, considerando velocidade, intervalos e grupos anteriores. Um grupo executa os filhos em ordem. Um loop também leva em conta sua quantidade de repetições. Abra o grupo por duplo clique ou por **Abrir grupo**. **Grupo anterior** retorna ao nível pai.

Use **Editar** para os parâmetros individuais. Selecione uma ou mais linhas com Ctrl ou Shift e clique em **Executar seleção** para um passe na ordem da lista. Arraste uma linha para reorganizar as ações no nível atual. **Exportar** salva o projeto completo em JSON versionado. A importação verifica tipo de projeto, versão, ações e limites antes de substituir a sequência.

## Configurações e recuperação

A escolha de tema e idioma é aplicada ao retornar à central. Há opções de janela sempre visível e minimização para a bandeja. Clique no ícone da bandeja para restaurar a janela. A restauração dos padrões pede confirmação e substitui as preferências e sequências locais. Arquivos de perfil exportados permanecem disponíveis.

Ao salvar, a aplicação grava um arquivo temporário e substitui o arquivo anterior. Quando existe uma versão anterior, ela fica em `.bak`. Se as configurações estiverem corrompidas, o aplicativo preserva o arquivo com sufixo `.damaged-...` e tenta recuperar a cópia. A exportação de configurações inclui todas as sequências locais salvas.

## Comportamento do Windows

Os tempos são metas do agendador. Carga da máquina, aplicativos de destino e temporização do Windows afetam os resultados. Uma aplicação com nível de integridade mais alto pode recusar entradas. A automação opera com os privilégios normais do usuário.

A limpeza de teclas e botões ocorre ao parar, pausar, voltar, fechar e tratar falhas. Encerramento forçado do processo, queda de energia ou erro do sistema podem impedir a execução dessa limpeza. Coordenadas fixas representam pixels físicos no desktop virtual. Mudanças na disposição, resolução ou escala dos monitores podem exigir nova captura.

