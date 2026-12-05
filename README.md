# OPERATION: BLACK ZONE

Jogo tático policial 2D (vista de cima) para Android e iOS, feito em Unity 6. Lideras uma equipa de 5 agentes numa operação de resgate de reféns no *Edifício Kestrel*: escolhe o operador (6 disponíveis, cada um com uma capacidade), o equipamento (arma principal, secundária ou taser, colete, flashbang ou fumo), grita ordens, arromba portas, algema quem se rende e tira os civis em segurança. Visão limitada à lanterna, deteção por som, suspeitos que podem fingir render-se e nota final pela operação.

- Design do jogo: [Docs/GDD.md](Docs/GDD.md)
- Arquitetura técnica: [Docs/TechnicalArchitecture.md](Docs/TechnicalArchitecture.md)
- Configuração no Unity e lista de testes: [Docs/SETUP.md](Docs/SETUP.md)

> **Estado:** o código foi escrito sem acesso ao Unity e ainda não foi compilado. A primeira execução do workflow é a primeira compilação; se falhar, os erros aparecem no separador **Actions**.

## Jogar no telemóvel (Android)

Cada push para `main` compila um APK no GitHub Actions e publica-o em **Releases**.

1. No telemóvel, abre **https://github.com/Raffapixel/operation-black-zone/releases/latest**
2. Descarrega `OperationBlackZone.apk`.
3. Abre o ficheiro e, quando o Android pedir, permite **instalar apps desconhecidas** para o browser ou o gestor de ficheiros.
4. Ao instalar uma build nova, se o Android disser que a app "entra em conflito", desinstala a anterior primeiro (cada build é assinada com uma chave de debug diferente).

Para compilar de novo sem fazer push: **Actions → Build Android APK → Run workflow**.

## Configurar a licença Unity (uma vez)

O GitHub Actions precisa de uma licença Unity (a Personal é gratuita) para compilar.

1. Instala o [Unity Hub](https://unity.com/download), inicia sessão com a tua conta Unity e ativa uma licença **Personal** (Preferences → Licenses → Add).
2. O Hub cria o ficheiro de licença em `C:\ProgramData\Unity\Unity_lic.ulf` (Windows).
3. Adiciona três secrets ao repositório. Podes usar **Settings → Secrets and variables → Actions → New repository secret**, ou correr isto no PowerShell:

```powershell
gh secret set UNITY_LICENSE --repo Raffapixel/operation-black-zone --body (Get-Content C:\ProgramData\Unity\Unity_lic.ulf -Raw)
```
```powershell
gh secret set UNITY_EMAIL --repo Raffapixel/operation-black-zone
```
```powershell
gh secret set UNITY_PASSWORD --repo Raffapixel/operation-black-zone
```

Os dois últimos comandos pedem o valor sem o mostrar no ecrã. Se a tua conta Unity usa login Google/Apple, define primeiro uma palavra-passe em id.unity.com.

4. **Actions → Build Android APK → Run workflow.** A primeira build demora cerca de 30–60 minutos; as seguintes são mais rápidas (cache).

## Abrir no Unity (PC)

1. Unity Hub → **Add project from disk** → escolhe esta pasta. Usa a versão do `ProjectSettings/ProjectVersion.txt` (6000.3.30f1).
2. Menu **Black Zone → Create Prototype Scene** e carrega em Play.
3. Controlos no PC: WASD, rato para apontar e disparar, Shift andar em silêncio, F gritar, E usar (manter para algemar), Q trocar arma, G tático, R recarregar, C equipa seguir/manter, F1 mostrar os sticks táteis.
4. Menu **Black Zone → Build Android APK** gera `Build/Android/OperationBlackZone.apk` localmente.

## Estrutura

```
Assets/_Project/Scripts/   código do jogo (ver Docs/SETUP.md §8)
Assets/_Project/Editor/    BuildScript: cria a cena e compila o APK
.github/workflows/         build Android automática (GameCI)
Docs/                      GDD, arquitetura, setup
```
