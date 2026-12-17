# Jona Automation 2.0

Central de automação offline para Windows x64, desenvolvida em C# e WPF sobre o .NET 10 LTS. A central abre uma ferramenta por vez no mesmo processo. O mouse e o teclado são controlados pelas APIs do Windows, sem serviços residentes.

## Usar

Baixe os pacotes em [Releases](https://github.com/JonathasMateus/Jona-Automation/releases/tag/v2.0.0). Na pasta [2.0 - Jona Automation](<Aplicativo para lançamento/Aprovado para testes/2.0 - Jona Automation>), abra **Jona Automation.exe** ou instale **Jona Automation - Instalador x64.msi** para obter um atalho no Menu Iniciar. O runtime está incluído. Na primeira execução, o .NET extrai bibliotecas nativas para o cache local do usuário.

O portátil grava preferências na pasta `JonhFlow-data` ao lado do executável. Coloque-o em uma pasta com permissão de escrita. O MSI instala para o usuário atual e usa `%LOCALAPPDATA%\Jonh Labs\JonhFlow` para os dados. A opção `--portable` também ativa o armazenamento ao lado do executável. A confirmação de autoria por Authenticode depende de um certificado de assinatura de código. Esta distribuição é fornecida sem assinatura.

| Ferramenta | Uso |
| --- | --- |
| Auto Clicker | Repetir cliques na posição atual ou em coordenadas capturadas |
| Multi Clicker | Gravar e editar uma rota de pontos |
| Auto Keyboard | Montar sequências de teclas com tempos individuais |
| Macro Recorder | Gravar uma sessão de mouse e teclado e reproduzi-la |
| Macro Studio | Editar ações, grupos e loops em uma linha do tempo |
| Configurações | Escolher idioma, tema, atalhos e comportamento das janelas |

Consulte o [manual de utilização](docs/MANUAL.md), as [decisões técnicas](docs/ARQUITETURA.md), os [resultados da versão 2.0](<Aplicativo para lançamento/Aprovado para testes/2.0 - Jona Automation/README.md>).

## Compilar e testar

Em Windows x64 com o SDK .NET 10 e PowerShell, a partir desta pasta:

```powershell
dotnet build src/JonhFlow -c Release
dotnet run --project tests/JonhFlow.Tests -c Release
.\build\Release.ps1
```

Para indicar a localização do SDK, passe `-Dotnet 'C:\caminho\dotnet.exe'` ao script. O primeiro restore da distribuição precisa dos pacotes de runtime oficiais do SDK. O aplicativo distribuído funciona offline. Os testes usam um executável próprio, sem bibliotecas de teste de terceiros.

A geração do MSI usa o Windows Installer e o MakeCab do Windows. O script gera o ICO a partir do PNG fornecido, o executável autossuficiente, o MSI x64 e o arquivo `SHA256SUMS.txt`.

```powershell
Get-FileHash ".\Aplicativo para lançamento\Aprovado para testes\2.0 - Jona Automation\*.exe", ".\Aplicativo para lançamento\Aprovado para testes\2.0 - Jona Automation\*.msi" -Algorithm SHA256
```

Compare os dois valores com `SHA256SUMS.txt`. O hash identifica estes arquivos específicos.



