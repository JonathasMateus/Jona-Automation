# Arquitetura e decisões

## Ciclo de vida

`App` possui a central e, no máximo, uma `ToolWindow`. Cada janela cria o modelo de apresentação e os recursos do módulo sob demanda. O comando da central oculta a janela principal. Ao voltar, a janela aguarda o cancelamento, finaliza a captura, remove os registros globais, persiste o projeto e restaura a central. Um mutex de sessão impede uma segunda instância do aplicativo.

O projeto separa o modelo JSON e o motor em `Core`, a integração nativa em `Windows` e as views WPF em `Ui`. `ToolViewModel` representa o projeto ativo, o estado da sessão e o ciclo de vida da gravação. O WPF usa comandos, notificações e bindings para navegação, edição e estado. Diálogos, hooks de janela, seleção visual e timers de apresentação pertencem à view.

## Execução e entradas

O motor executa em um worker dedicado. Uma trava protege mudanças de estado, relógio, cancelamento e entradas mantidas. O agendamento acompanha prazos acumulados de um Stopwatch. O worker espera por um timer nativo de alta resolução ou pelo sinal de parada. Há uma espera alternativa para sistemas sem esse timer. O motor ressincroniza atrasos grandes e limita a cadência de repetições sem intervalo.

As transições passam de Inativo ou Erro para Preparando e Executando, ou para Gravando após autorização. Pausado retorna à modalidade anterior. Interrompendo encerra a execução e libera as entradas. Uma falha tratada leva a Erro e pode ser seguida de nova execução. Durante a pausa as entradas são soltas e a contagem de tempo para.

`IOutput` desacopla a execução da área de trabalho. O backend Windows usa SendInput com um marcador em dwExtraInfo, coordenadas absolutas do desktop virtual e identificação de teclas estendidas. O gravador ignora eventos injetados e o marcador. O contador de cliques exclui cliques bloqueados pelo próprio aplicativo. Os atalhos usam RegisterHotKey com MOD_NOREPEAT e registro transacional por janela.

Quando o projeto envia teclas, um filtro físico de curta duração passa a reconhecer os controles. Ele acompanha apenas modificadores e disparadores de controle, sem guardar o conteúdo digitado. O JonhFlow libera as reservas nativas das teclas presentes no projeto para que as entradas simuladas cheguem ao destino. O filtro ignora entradas marcadas pelo motor e entradas injetadas, consome o atalho físico e bloqueia repetições antes de despachar o comando. Ao final, a janela recompõe os registros nativos e remove o filtro. A reprodução evita pressionar entradas já mantidas fisicamente pelo usuário.

A captura de coordenadas usa uma sobreposição temporária por monitor. A aplicação declara PerMonitorV2. As coordenadas armazenadas são pixels físicos, inclusive negativos. Os limites do desktop são consultados ao emitir movimentos.

## Dados e limites

Os arquivos JSON contêm dados de ações conhecidas. O leitor rejeita versões incompatíveis, membros desconhecidos, valores fora de faixa e tipos de ação não admitidos pelo módulo. Não há interpretador de scripts, campos de processo, plugins executáveis nem carregamento de tipos a partir do JSON. O limite é de 64 MiB por arquivo, 250 mil ações por projeto e 12 níveis de aninhamento. A gravação é finalizada ao atingir 175 mil eventos para reservar espaço para as liberações pendentes.

A interface atualiza o estado durante a atividade a cada 150 ms. O timer de estado para quando a atividade termina. A escrita automática agrupa alterações em uma janela de 650 ms. O MSI e os testes são componentes de distribuição e desenvolvimento. O aplicativo em uso não necessita de rede ou processos auxiliares.

