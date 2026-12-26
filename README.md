<h1 align="center">
  <img src="docs/images/sam.svg" width="100%" alt="Steam Achievement Manager">
</h1>

<p align="center">
  <strong>Manage Steam achievements, track trading cards and discover free games on Windows.</strong>
</p>

<p align="center">
  <a href="README.ru.md"><strong>По-русски</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/Mil1n/Steam-Achievement-Manager/releases/download/7.2.0/SteamAchievementManager-7.2.0.zip"><strong>↓ Download 7.2.0 · ZIP</strong></a> &nbsp;·&nbsp;
  <a href="https://github.com/Mil1n/Steam-Achievement-Manager/releases/tag/7.2.0">Release and SHA-256</a> &nbsp;·&nbsp;
  <a href="#quick-start">Quick start</a> &nbsp;·&nbsp;
  <a href="#steam-trading-cards">Cards</a> &nbsp;·&nbsp;
  <a href="#free-games-and-giveaways">Giveaways</a> &nbsp;·&nbsp;
  <a href="#library-wide-unlocks">All games</a> &nbsp;·&nbsp;
  <a href="#build">Build</a> &nbsp;·&nbsp;
  <a href="#help">Help</a>
</p>

<p align="center">
  <samp>Windows x86 &nbsp; / &nbsp; .NET Framework 4.8 &nbsp; / &nbsp; English + Русский &nbsp; / &nbsp; zlib</samp>
</p>

| Library · Dark theme | Achievements · Light theme |
| :--- | :--- |
| [![Eight game cards with installed badges and favorite stars](docs/images/library-en.png)](docs/images/library-en.png) | [![Blue Horizon with two of four achievements unlocked and one pending unlock](docs/images/editor-en.png)](docs/images/editor-en.png) |

<p align="center"><em>SAM 7.3 · All screenshots use fictional games and sample data. Select an image to enlarge it.</em></p>

> [!NOTE]
> **The Cards tab is available in 7.3 on `master`.** [Build this revision](#build) to try it. The 7.2.0 download above predates trading card support.

### Features

| Task | Where to go | What to expect |
| --- | --- | --- |
| Get Steam trading cards | **Cards → Trading cards** | Check the game badge, choose a mode and track inventory changes. |
| Unlock achievements in a game | **Achievements → Unlock all** | The button shows the number of eligible changes. Filtering limits the action to visible rows. |
| Find a giveaway | **Free games** | Gold labels identify 100% discounts. Add a game by store link or AppID. |
| Process your library | **Unlock across all games (Warning)** | Review the list of games first. SAM starts sending changes to Steam after confirmation. |

## Quick start

1. **Get the app.** Download the [Windows ZIP](https://github.com/Mil1n/Steam-Achievement-Manager/releases/download/7.2.0/SteamAchievementManager-7.2.0.zip) or [build the solution](#build). Extract the entire package into its own folder outside the Steam installation. Keep the two executables, both configuration files and `SAM.API.dll` together.
2. **Check the account.** Start the Steam desktop client and sign in. Launch **`SAM.Picker.exe`**. SAM uses the current Steam session without asking for your password.
3. **Choose a game.** Search by title, click a card, or type the numeric AppID and press **Enter**. In a Steam store URL such as `/app/440/`, the AppID is `440`.
4. **Explore.** Star a game to keep it in Favorites. Use the theme and language buttons in the library before opening a game. Steam supplies the language of achievement descriptions.

> [!WARNING]
> Changes affect the signed-in Steam account. Some edits are irreversible and some games prohibit external changes. Check the rules for your game. **Reset stats** on the **Statistics** tab is a separate operation that can reset all statistics and optionally all achievements.

## How edits work

**1 · Stage** &nbsp; Select an achievement or choose **Unlock all** at the top right. A search or filter changes the button to **Unlock visible**. The count excludes protected and already selected rows. Use **More** to lock visible achievements or invert the selection. The progress bar shows the last state read from Steam.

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

## Steam Trading Cards

| Library · Card support | Game · Session and inventory |
| :--- | :--- |
| [![Cards tab with games that support Steam Trading Cards](docs/images/cards-en.png)](docs/images/cards-en.png) | [![Two launch options, session duration and inventory check](docs/images/session-en.png)](docs/images/session-en.png) |

1. Open **Cards**. SAM lists games with known card support first. Select **With cards** to hide games with missing support data.
2. Select a game and open **Badge** to check your remaining drops. A game can support cards even after you have used all your drops.
3. Select **Check inventory** to record the initial number of regular and foil cards for this window. Optionally enable automatic checks every three minutes.
4. Select **Play** to start the game through Steam. If the game is missing from your computer, **Launch in Steam** may prompt you to install it.

### Timed background session

Choose 30 minutes or 1, 2 or 4 hours. Acknowledge the risk and press **Start session**. SAM keeps the selected game active in Steam without launching the game itself. Press **Stop** or close the window to end the session. It also ends when time runs out, the account changes or access is lost. Closing SAM leaves separately launched games running.

> [!WARNING]
> A background session may increase playtime, affect refund eligibility and put your account at risk. Review the [Steam Subscriber Agreement](https://store.steampowered.com/subscriber_agreement/). Steam controls the timing and number of drops. Existing drop limits still apply.

**Reading the counter.** At your request, SAM checks the public Steam Community inventory for the signed-in SteamID. Changes since the first check include purchases, trades and other item transfers. SAM needs no password or API key. If the inventory is private or unavailable, automatic checks pause. Use **Inventory** to check your items in the Steam client.

## Free games and giveaways

<p align="center"><img src="docs/images/free-en.png" width="840" alt="Free games tab with two example giveaways and six free games"></p>

1. Open **Free games**. SAM requests up to 50 results each for free games and special offers from Steam Store. Star an offer to pin it to the top.
2. Found a promotion elsewhere? Paste a store link like `https://store.steampowered.com/app/440/` or an AppID into the search field and choose **+ Add game**. SAM checks the price and pins eligible offers. If the check fails, you can still open the store page.
3. Select a card, check your regional price, terms and deadline, then claim the license **in Steam Store**. Return to **All games** and press <kbd>F5</kbd> to refresh your library.

The selection may be incomplete. The open tab refreshes every ten minutes. Press <kbd>F5</kbd> to check now. Expired promotions drop out on refresh. If the feed fails, select **Steam Store** to open [Steam search](https://store.steampowered.com/search/?maxprice=free&category1=998).

## Library-wide unlocks

> [!WARNING]
> **Unlock across all games (Warning)** includes every game SAM found on your account, even when searching or viewing Favorites. Check the list carefully. Once you start, SAM sends changes without prompting for each game. Some changes may be irreversible.

Close individual editors. Select the orange button at the bottom of the library, then review the game count and AppIDs. Tick the confirmation box and choose **Start unlocking** to proceed. If the catalog is unavailable, the list only includes games discovered locally.

<details>
<summary><strong>Preview the confirmation window and read the report</strong></summary>

<p align="center"><img src="docs/images/batch-en.png" width="708" alt="Confirmation window listing eight games with a warning and an unchecked consent box"></p>

SAM processes games one at a time and checks the account and game access. The queue excludes demos, mods and store offers. SAM submits only eligible locked achievements. It skips protected entries and leaves statistic values alone.

| Result | Meaning |
| --- | --- |
| **Verified +N** | Steam acknowledged the write and N changes matched on read-back. |
| **Nothing to unlock** | There are no editable locked achievements. |
| **Unavailable** or **Error** | Check game access, the Steam client and the local statistics schema. |
| **Check in Steam** | The write could not be verified. Reload the game before retrying. |

**Stop** cancels the rest of the queue. An in-flight save can still complete. Use **Copy report** when the queue finishes to keep the results for each processed game.

</details>

## Keyboard shortcuts

| Key | In the library | In the game window |
| --- | --- | --- |
| <kbd>Ctrl</kbd> + <kbd>F</kbd> | Search by title or AppID | Search achievements |
| <kbd>↑</kbd> <kbd>↓</kbd> <kbd>←</kbd> <kbd>→</kbd> | Move between cards | Move between rows |
| <kbd>Space</kbd> | Toggle a favorite or pin an offer | Toggle an achievement |
| <kbd>Esc</kbd> | Clear the search | Clear the search or cancel a cell edit |
| <kbd>Ctrl</kbd> + <kbd>S</kbd> | — | Open the review dialog |
| <kbd>F5</kbd> | Reload the library or offers | Request fresh Steam data |

## Help

<details>
<summary><strong>How do I verify a download?</strong></summary>

The executables are unsigned. If the release notes include a SHA-256 checksum, compare it with the ZIP before running SAM. In PowerShell, substitute the name of the archive you downloaded.

```powershell
Get-FileHash .\SteamAchievementManager-7.2.0.zip -Algorithm SHA256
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

SAM stores the language, theme, favorite AppIDs, pinned offer IDs, public catalog and cached artwork under `%LOCALAPPDATA%\Mil1n\SAM`. With both windows closed, removing the `artwork` subfolder clears downloaded images. Removing the whole SAM folder also clears preferences and favorites. Steam stores account data separately.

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
# 22 offline checks
.\SAM.Tests\bin\x86\Release\net48\SAM.Tests.exe

# The same checks plus seven window tests in a graphical session
.\SAM.Tests\bin\x86\Release\net48\SAM.Tests.exe --ui
```

The tests use temporary settings and simulated Steam responses. They cover schema parsing, filters, statistic rules, failed saves, callback matching and read-back verification. Other checks cover sale prices, card counts, timers, account changes and worker communication. Live card drops, store offers and Steam writes still require verification on Windows.

</details>

<details>
<summary><strong>Find your way around the code</strong></summary>

| Directory | Responsibility |
| --- | --- |
| [SAM.Picker](SAM.Picker/) | Library discovery, cards, inventory, store offers and the queue |
| [SAM.Game](SAM.Game/) | Achievements, statistics, schema parsing and background sessions |
| [SAM.API](SAM.API/) | Steam client bindings and callbacks |
| [SAM.Shared](SAM.Shared/) | Shared controls, preferences, downloads and artwork |
| [SAM.Tests](SAM.Tests/) | Offline tests and simulated window sessions |

</details>

## Contributing

[Report an issue](https://github.com/Mil1n/Steam-Achievement-Manager/issues) with your Windows version, SAM version, AppID, steps to reproduce and the exact message. Keep credentials, account identifiers and session tokens private. For a pull request, run the Release x86 tests and leave generated outputs out of the commit.

### Ideas for future work

- **Queue exclusions.** Let people deselect individual games during review to reduce the risk of unintended changes.
- **Change history.** A local snapshot taken before each write could help identify what Steam accepted after a disconnect.
- **Accessibility.** Expose achievement rows and progress values to screen readers.

## Credits and license

This fork modifies [Steam Achievement Manager 7.0.41](https://github.com/gibbed/SteamAchievementManager/tree/de8b71048a0cee3c3e97cd8535e0f55ca86513e4) by Rick Gibbed and [contributors](https://github.com/gibbed/SteamAchievementManager/graphs/contributors), including Pavel Djundik and Laurent B. Original interface assets include [Fugue Icons](https://p.yusukekamiyamane.com/).

Distributed under the [zlib license](LICENSE.txt). Preserve the original notices and identify modified versions. This project is independent of Valve Corporation.
