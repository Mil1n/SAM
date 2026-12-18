<h1 align="center">
  <img src="docs/images/sam.svg" width="100%" alt="Steam Achievement Manager">
</h1>

<p align="center">
  <strong>Browse your Steam library, track achievements and review every edit before you save.</strong>
</p>

<p align="center">
  <a href="README.ru.md"><strong>По-русски</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/Mil1n/SAM/releases">Windows releases</a> &nbsp;·&nbsp;
  <a href="#quick-start">Quick start</a> &nbsp;·&nbsp;
  <a href="#build">Build</a> &nbsp;·&nbsp;
  <a href="#help">Help</a>
</p>

<p align="center">
  <samp>Windows x86 &nbsp; / &nbsp; .NET Framework 4.8 &nbsp; / &nbsp; English + Русский &nbsp; / &nbsp; zlib</samp>
</p>

| Library · Dark theme | Achievements · Light theme |
| :--- | :--- |
| [![Eight game cards with installed badges and favorite stars](docs/images/library-en.png)](docs/images/library-en.png) | [![Blue Horizon with two of four achievements unlocked and one pending unlock](docs/images/editor-en.png)](docs/images/editor-en.png) |

<p align="center"><em>SAM 7.1 with sample data. Select either screenshot to enlarge it.</em></p>

> [!NOTE]
> **7.1.0 preview** · This branch includes the new interface. Check the version on the [Releases page](https://github.com/Mil1n/SAM/releases) or [build this revision](#build). Offline tests cover both windows. Live Steam integration on Windows still needs verification.

## Quick start

1. **Get the app.** Download the Windows ZIP from a release or build the solution. Extract the entire package into its own folder outside the Steam installation. Keep the two executables, both configuration files and `SAM.API.dll` together.
2. **Check the account.** Start the Steam desktop client and sign in. Launch **`SAM.Picker.exe`**. SAM uses the current Steam session without asking for your password.
3. **Choose a game.** Search by title, click a card, or type the numeric AppID and press **Enter**. In a Steam store URL such as `/app/440/`, the AppID is `440`.
4. **Explore.** Star a game to keep it in Favorites. Use the theme and language buttons in the library before opening a game. Steam supplies the language of achievement descriptions.

> [!WARNING]
> Changes affect the signed-in Steam account. Some edits are irreversible and some games prohibit external changes. Check the rules for your game. **Reset stats** is a separate operation that can reset all statistics and optionally all achievements.

## How edits work

**1 · Stage** &nbsp; Select an achievement or use **Visible items** to change the filtered list. Protected achievements are skipped. The progress bar shows the last state read from Steam.

**2 · Review** &nbsp; Search by name, description or internal ID. Filters preserve your draft. Select **Edited** to see staged achievements or **Review changes** to see all edits across both tabs, including hidden rows.

**3 · Verify** &nbsp; Choose **Apply to Steam** to send the draft. SAM waits for Steam to respond, then reads the changed values back and compares them with the draft.

<details>
<summary><strong>Example · One achievement and one statistic</strong></summary>

In the screenshots, two of four achievements are already unlocked. Selecting **Open water** [stages an unlock](docs/images/editor-en.png). Changing **Voyages** from 5 to 6 on the Statistics tab adds a second entry. Both appear in the same review, even if a search hides the achievement.

<p align="center"><img src="docs/images/review-en.png" width="660" alt="Review showing the pending Open water unlock and the Voyages change from 5 to 6"></p>

**Discard** clears the local draft. It cannot reverse a change Steam already accepted.

</details>

<details>
<summary><strong>Statistic limits and protected values</strong></summary>

Enable editing on the **Statistics** tab and edit the **Value** column. Use your Windows decimal separator. The editor checks the game's declared range, maximum change and increase-only rules. Protected and trusted-server values stay read-only. Steam may apply additional restrictions.

</details>

### Keyboard shortcuts

| Key | In the library | In the game window |
| --- | --- | --- |
| <kbd>Ctrl</kbd> + <kbd>F</kbd> | Search by title or AppID | Search achievements |
| <kbd>↑</kbd> <kbd>↓</kbd> <kbd>←</kbd> <kbd>→</kbd> | Move between cards | Move between rows |
| <kbd>Space</kbd> | Toggle a favorite | Toggle an achievement |
| <kbd>Esc</kbd> | Clear the search | Clear the search or cancel a cell edit |
| <kbd>Ctrl</kbd> + <kbd>S</kbd> | — | Open the review dialog |
| <kbd>F5</kbd> | Reload the library | Request fresh Steam data |

## Help

<details>
<summary><strong>How do I verify a download?</strong></summary>

The executables are unsigned. If the release notes include a SHA-256 checksum, compare it with the ZIP before running SAM. In PowerShell, substitute the name of the archive you downloaded.

```powershell
Get-FileHash .\SteamAchievementManager-7.1.0.zip -Algorithm SHA256
```

</details>

<details>
<summary><strong>A game is missing or the catalog is unavailable</strong></summary>

Check **Game types** and clear the search. SAM combines the [public catalog](https://gib.me/sam/games.xml) with local library manifests, known game schemas, favorites and the last cached catalog. Steam checks ownership of each candidate. When the catalog is unavailable the list can be incomplete. Enter the AppID directly to open the game.

If the editor cannot load the game schema, try launching the game through Steam once, close it and refresh SAM.

</details>

<details>
<summary><strong>Steam timed out or returned different values</strong></summary>

Some changes may already have reached Steam. Review the draft, take note of any edits you want to keep, then refresh and compare the current state before retrying. Refreshing can discard the draft. Avoid using **Reset stats** to troubleshoot a failed save.

</details>

<details>
<summary><strong>Where are settings and images stored?</strong></summary>

SAM stores the language, theme, favorite AppIDs, public catalog and cached artwork under `%LOCALAPPDATA%\Mil1n\SAM`. With both windows closed, removing the `artwork` subfolder clears downloaded images. Removing the whole SAM folder also clears preferences and favorites. Steam stores account data separately.

</details>

## Build

Use Visual Studio 2022 with **.NET desktop development**, the [.NET Framework 4.8 Developer Pack](https://dotnet.microsoft.com/download/dotnet-framework/net48) and NuGet CLI. Open Developer PowerShell in the repository root.

```powershell
nuget restore SAM.sln
msbuild SAM.sln /m /p:Configuration=Release /p:Platform=x86
.\upload\SAM.Picker.exe
```

The solution targets x86 for the native Steam client bindings. It also runs on 64-bit Windows with x86 support. Release builds go to `upload\`. Include [LICENSE.txt](LICENSE.txt) when distributing a build.

<details>
<summary><strong>Run the tests without Steam</strong></summary>

```powershell
# 13 offline checks
.\SAM.Tests\bin\x86\Release\net48\SAM.Tests.exe

# The same checks plus two window tests in a graphical session
.\SAM.Tests\bin\x86\Release\net48\SAM.Tests.exe --ui
```

The tests use temporary settings and simulated Steam responses. They cover schema parsing, filters, statistic rules, failed saves, callback matching and read-back verification.

</details>

<details>
<summary><strong>Find your way around the code</strong></summary>

| Directory | Responsibility |
| --- | --- |
| [SAM.Picker](SAM.Picker/) | Library discovery, search, favorites and game launch |
| [SAM.Game](SAM.Game/) | Achievement and statistic models, schema parsing, review and saving |
| [SAM.API](SAM.API/) | Steam client bindings and callbacks |
| [SAM.Shared](SAM.Shared/) | Shared controls, preferences, downloads and artwork |
| [SAM.Tests](SAM.Tests/) | Offline tests and simulated window sessions |

</details>

## Contributing

[Report an issue](https://github.com/Mil1n/SAM/issues) with your Windows version, SAM version, AppID, steps to reproduce and the exact message. Keep credentials, account identifiers and session tokens private. For a pull request, run the Release x86 tests and leave generated outputs out of the commit.

Potential next steps include snapshots for reversible edits, screen-reader support, per-monitor scaling and achievement rarity.

## Credits and license

This fork modifies [Steam Achievement Manager 7.0.41](https://github.com/gibbed/SteamAchievementManager/tree/de8b71048a0cee3c3e97cd8535e0f55ca86513e4) by Rick Gibbed and [contributors](https://github.com/gibbed/SteamAchievementManager/graphs/contributors), including Pavel Djundik and Laurent B. Original interface assets include [Fugue Icons](https://p.yusukekamiyamane.com/).

Distributed under the [zlib license](LICENSE.txt). Preserve the original notices and identify modified versions. This project is independent of Valve Corporation.
