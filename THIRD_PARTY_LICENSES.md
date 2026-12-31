# Third-party licenses

Game Streaming Helper itself is under the [MIT License](LICENSE). This file lists the work of others: what comes inside the package, and what the
app can download for you from its own makers.

## Inside the package

| Component | Used for | License | Copyright |
|---|---|---|---|
| [.NET runtime](https://github.com/dotnet/runtime) and [WPF](https://github.com/dotnet/wpf) | Running the app and its small programs; nothing to install apart | MIT ([notices of the runtime](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT)) | .NET Foundation and Contributors |
| [System.Diagnostics.EventLog](https://www.nuget.org/packages/System.Diagnostics.EventLog) | Reading Windows events for the diagnostic package | MIT | .NET Foundation and Contributors |
| [Microsoft.Extensions.DependencyInjection](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection) | Putting the parts of the app together | MIT | .NET Foundation and Contributors |
| [Velopack](https://github.com/velopack/velopack) | Installer and updates of the app | MIT | 2021 Caelan Sayler; 2024 Velopack Ltd. |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) | Icons of the screens | MIT | 2020 Microsoft Corporation |

The MIT License, which covers all of them:

> Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the
> "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish,
> distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the
> following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
> MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY
> CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE
> SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Not inside: separate programs, each under its own license

None of these is in the package, and none is changed by the app. They are separate programs that you install, or that the app downloads from the
address in its approved list ([ApprovedComponents.cs](src/GameStreamingHelper.Protocol/ApprovedComponents.cs)) after you ask for it.

| Program | License |
|---|---|
| [Sunshine](https://github.com/SunshineStream/Sunshine) | GPL-3.0 |
| [Playnite](https://github.com/JosefNemec/Playnite) | MIT |
| [ViGEmBus](https://github.com/nefarius/ViGEmBus) | BSD-3-Clause |
| [RivaTuner Statistics Server (RTSS)](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) | Freeware, closed source |
