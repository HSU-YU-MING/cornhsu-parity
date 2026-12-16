# Parity 開發指南

設計還原度的**屬性級**自動檢查(.NET 10、C#):把 Figma／快照的數值與真實渲染的數值逐項比，
落差超過門檻就讓 CI 紅燈。功能、設定檔格式、比什麼不比什麼見 [README.md](README.md)
(使用者文件，中英雙份)；未完成與已知盲點見 [ROADMAP.md](ROADMAP.md)；版本史見
[CHANGELOG.md](CHANGELOG.md)。這份是開發慣例。

**發版流程的共通部分寫在全域 skill `nuget-packages`**(`~/.claude/skills/nuget-packages/SKILL.md`)
——tag 是版本真相源、Trusted Publishing、csproj 版號固定 `0.0.0-dev`，那裡有，這裡不重複。
本 repo 特有的部分在下面「發版:本 repo 特有」。

## 指令

- 建置:`dotnet build Parity.slnx -c Release`
- 測試:`dotnet test Parity.slnx -c Release`(條數以 README「At a glance」為準——那格有
  `verify-readme-facts.ps1` 守門;這裡不寫數字,寫了就會像以前停在 227 條那樣靜靜過期)
- 排版守門:`dotnet format Parity.slnx --verify-no-changes`——CI 有獨立 job，不過就紅
- README 數字守門:`.\scripts\verify-readme-facts.ps1`(`-Update` 一鍵重貼兩份 README，
  `-NoBuild` 沿用既有建置)。**本機沒有 pwsh，用 Windows PowerShell 5.1 跑**(腳本存成
  UTF-8 with BOM 就是為了這件事);CI 用 runner 內建的 `pwsh`
- 離線示範(不需 Figma token、不需網路;本機建置是 `0.0.0-dev`,不送匿名統計——加 `--stats-preview` 看它會送什麼):
  ```
  dotnet run --project src/Parity.Cli -c Release --no-build -- check --config samples/demo/parity.config.json
  ```
  **預期 exit 1**——示範頁是刻意做壞的，GATE FAIL 才是對的行為。CI 另外用 `jq -e` 斷言
  report.json 的計數(11/12 配對、5 serious + 1 soft minor,見 ci.yml 那一步的註解);
  `CliBrowserTests.The_offline_demo_produces_exactly_the_counts_ci_asserts` 對 demo 的乾淨複本實跑、
  拿 ci.yml 裡的數字比對,量測或配對一改本機就先紅。數字要改時兩邊一起看
- 首次跑真瀏覽器測試前:`dotnet run --project src/Parity.Cli -- install-browser`
- 本機乾跑封裝(不發佈):見 [RELEASING.md](RELEASING.md) 最後一節

### 網頁外殼(Parity.Server + web/)

```
dotnet run --project src/Parity.Server -- create-project <名稱>          # 印一次 CI token
dotnet run --project src/Parity.Server -- create-invite <專案> <email> owner
dotnet run --project src/Parity.Server -- backup <檔案>                  # VACUUM INTO 線上備份
dotnet run --project src/Parity.Server                                   # http://127.0.0.1:4322
cd web && npm ci && npm run build      # 產物落 src/Parity.Server/wwwroot(gitignore)
cd web && npm run dev                  # vite dev，/api 代理到 127.0.0.1:4322
```

資料庫位置由 web host 與管理指令**共用同一個解析**(`ServerDatabase.ConnectionString`):
`ConnectionStrings:parity`(appsettings 或環境變數 `ConnectionStrings__parity`)→ `PARITY_SERVER_DB`(檔案路徑)
→ cwd(web host 是 ContentRoot)的 `parity-server.db`。2026-10-22 之前兩邊各讀各的,只設 `PARITY_SERVER_DB`
時管理指令與 web host 開的是不同檔。
`npm run build` 內含 `tsc --noEmit`，型別錯就不會產出——CI 的 `web-build` job 靠這點守門。

### EF migrations

- `Parity.Server.Data`:migrations 在該專案，**startup 是 `src/Parity.Server`**
  (`Microsoft.EntityFrameworkCore.Design` 常駐在 Server 專案，`PrivateAssets=all`)
- `Parity.Storage`(baseline db):Design 套件**刻意不常駐**——它會傳遞帶入
  `System.Security.Cryptography.Xml`(NU1903 高風險)污染審計。要產新 migration 時
  臨時裝、產完移除，csproj 裡有完整指令。

## 發版:本 repo 特有

四個 NuGet repo 裡**只有 Parity 已過 1.0**(2.0.0 起是 2.x)，規則跟其他三個開始分岔:

- **六面介面凍結**(config schema／CLI 與 exit code／action inputs／`report.json`／
  baseline schema／snapshot 格式)，破壞任一面升 major。量測語意演進 = minor + CHANGELOG
  開頭標「升級必做」。完整的**演進條款**在 CHANGELOG 的 1.0.0 節(2.0.0 節重申它適用於 2.x)，
  逐項審查過程在 `docs/Parity 1.0 介面凍結審查.md`，2.0.0 之後的六面現況在 `docs/公開介面盤點.md` 第 11 節
  (2.1.0 匿名統計的加法在第 12 節)。
- **每發一個 2.x 要把移動式 `v2` tag 前移**:`git tag -f v2 v2.x.y && git push -f origin v2`。
  README 教使用者用 `@v2`，忘了前移等於使用者永遠拿不到新版。
- **`v1` 停在 v1.1.0，不再前移、不再發 1.x**。那份 `action.yml` 不限 major(`@v1` 會裝到 2.x)，
  這是 2.0.0 發版時接受的副作用(見 RELEASING.md「2.0.0」一節)——**不要為了它補發 1.x**。
- `action.yml` 在 `version` 留空時裝 `"<major>.*"`(現在 `"2.*"`)，major 要跟 CHANGELOG 最新版一致;
  `verify-readme-facts.ps1` 也依最新版號的 major 檢查 README 的 `@vN`。發下一個 major 時兩邊一起改。
- **`parity push` 與伺服器協定是實驗性的,不在六面凍結內**(2.0.0 決定;範圍:push 的旗標、環境變數、exit code,
  `X-Parity-*` 標頭、HTTP 狀態碼、伺服器拒收規則,job summary 內容)。**何時納入凍結:Parity.Server 公開部署
  (網頁外殼 M5)的那一版**——CHANGELOG 要寫明「push 自本版起凍結」,並拿掉 `--help` 的 `(experimental)`;
  在那之前改 push 的介面走 minor。`report.json` 不受影響,一直是凍結面 4。
- **鐵則:`parity bug-report`(與日後任何「讓使用者回報」的功能)不得自動送出任何資料。** bug-report 本身不連網;只在本機
  整理、印出來給使用者看,網址只印出來。(**Parity 整體不是不連網的工具**:Figma 設計來源連 Figma API、`parity push`
  連使用者給的伺服器、2.1.0 起 `parity check` 預設送匿名統計到 stats.cornhsu.com——見下一條。對外文件不要寫成
  「Parity 不連網」。)**對外的說法要準確**:遮罩過的報告全文放在網址的 query string 裡,打開網址
  (使用者自己點,或 `--open` 交給瀏覽器)時就會送到 github.com、留在瀏覽器紀錄;issue 要使用者自己按送出才會建立。
  不要寫成「不送任何資料」。不收網址、route、selector、
  節點名稱、文字、Figma fileKey、token、檔案路徑(遮成 `<path>`)、環境變數內容:設定檔只經 `ConfigSummary` 的白名單
  欄位,整份文字再過 `Redaction`。`BugReportTests` 用一份塞滿秘密的設定檔斷言輸出裡一個都沒有——改這兩個類別時它必須綠。
  bug-report 是實驗性的,不在六面凍結內。
- **匿名使用統計(2.1.0,`src/Parity.Cli/UsageStats.cs`)。協定的唯一真相源是 `D:\擴充功能\nuget\stats-collector\PROTOCOL.md`**
  (與 XamlContrast 1.1 共用)。要改任何欄位:先改協定、收集站先上線新版,工具才能送——收集站對多一個、少一個欄位一律 400,
  工具這邊改了而收集站沒改,資料就靜靜全丟。**不在協定封閉集裡的屬性不送,也不替它發明家族**:`DiffEngine` 多一種屬性時
  `UsageStatsTests` 會紅,先回去改協定。未配對原因同理:`Matcher.UnmatchedReasons` 多一種時也會紅;執行時它會計入 `other`,
  不會被拒收,但要不要進協定要先決定。對使用者的承諾(只送計數、不影響結果、說明只在 stderr)寫在 README 的
  「Anonymous usage statistics」,改行為時兩份 README 一起改。
  - **預設打開是 `UsageStats.SendByDefault` 這一個常數**。倫理審查若要求主動同意就改它;協定還要求那時「第一次在終端機
    詢問」,目前沒有實作,Action 的 `share-stats` 預設值也要一起決定。
  - **研究資料不能混進自己的測試**,三道都不能拆:測試行程預設 `DO_NOT_TRACK=1`、只准送往 loopback、標記檔放暫存目錄
    (`tests/Parity.Tests/TestProcessDefaults.cs`);`ci.yml`/`release.yml` 整份設 `DO_NOT_TRACK: '1'`(release 是真版號,
    不是開發版;`RepoInvariantsTests` 守著)。要測送出的測試用 `EnvScope.StatsVariables` 清環境、`CORNHSU_STATS_URL`
    指到本機假站(`StatsCollectorStub`)。本機跑 `samples/demo` 是 `0.0.0-dev`,不會送。
  - job summary 那一行由 CLI 寫,只在 action 設了 `PARITY_STATS_JOB_SUMMARY=true` 時才寫(內部用,不是使用者的開關)。
- **2.1.0 已發佈(2026-10-28)**:發版前研究倫理對「預設打開」的確認已取得、收集站
  stats.cornhsu.com 已上線、說明頁上的 stats@cornhsu.com 收得到信(RELEASING.md「2.1.0」;背景:`D:\擴充功能\nuget\stats-collector\docs\歸檔\統計功能規劃.md`)。
- `release.yml` 的觸發**刻意只認三段式 `v[0-9]*.[0-9]*.[0-9]*`，不是 `v*`**——`v1` 也符合
  `v*`，每次前移都會誤觸發一次注定失敗的 release(1.0.0／1.1.0 各踩一次，run #27/#29)。
  **不要「順手」改回 `v*`。**
- `CHANGELOG.md` 是**推 tag 之前**的版本真相源:`verify-readme-facts.ps1` 的「發佈版數」
  與「最新版號」都對著它數，`release.yml` 再確認 tag 與 CHANGELOG 頂端一致。
- 發兩個通路(NuGet + npm)。`npm/cornhsu-parity/package.json` 的版號固定
  `0.0.0-placeholder`，由 `npm/prepare.mjs` 在發布時改寫——**跟 csproj 的 `0.0.0-dev` 一樣不要改**。
- `NuGet/login` 已釘 commit SHA(`8d196754b4036150537f80ac539e15c2f1028841` = v1.2.0)。
  **不要改回 `@v1`**;上游出新版要更新時，四個 NuGet repo 一起換 SHA。

## 曾經的文件漂移(2026-08-26～27 已全數修掉,留紀錄)

這四條都修完了,寫在這裡是因為**它們的成因會重演**:

- **CHANGELOG 掉了 `## 1.1.0` 標題**(`883589b` 修)。網頁外殼 M1 本意是新增「未發佈」區,
  卻把 `## 1.1.0` 就地換掉,已發佈內容被併進未發佈區。
  > **最陰的是**:`verify-readme-facts.ps1` 對著 CHANGELOG 數版本,真相源被污染之後
  > 它是綠燈、數出「26 版/最新 1.0.0」而實際是 27 版/1.1.0——**守門員抓不到自己在說謊**。
  > 教訓:守門員與被守對象共用真相源時,污染真相源會讓守門靜靜失效。
  > 所以**新增「未發佈」區要用插入,不要就地改標題**。
- **README / ROADMAP 停在網頁外殼動工之前**(`00445ae` 修)。`Parity.Server` / `web/`
  在對外文件上完全不存在。**動了架構就要同步兩份 README**(英文是主檔)。
- **CHANGELOG 未發佈區寫著已被拆掉的 `PARITY_SERVER_ALLOW_REMOTE=1`**(同上修)。
- **dependabot 註解的 SQLitePCLRaw 版本寫錯**(3.0.3,實為 3.0.5)。升版時註解要跟著改。

## 架構要點與刻意取捨

- **一個引擎、多個外殼。** `Parity.Engine` 是純函式庫，只比對兩棵正規化的樹;
  `FidelityEngine` 是唯一進入點。外殼有三家:CLI(`Parity.Cli`)、本機報告 UI
  (`parity serve`，零建置 SPA 放 `src/Parity.Cli/wwwroot`)、網頁儀表板
  (`Parity.Server` + `web/`)。**引擎不知道外殼存在**。
- **鐵則:雲端不跑瀏覽器。** `Parity.Server` 唯一收掃描結果的入口是 `POST /api/runs`，收的是
  **已經跑完的報告**(其他寫入端點只管登入、邀請、成員、token 與刪除 run);不存在任何
  「給我 URL 我去掃」的端點。掃描永遠發生在本機／CI。
  這條鐵則的實體化就是 **`Parity.Server.csproj` 永遠不引用 Playwright**——不要為了任何
  方便把它加進去。而且不只它自己:伺服器整張專案參考圖(`Parity.Server` → `Parity.Server.Data`
  → `Parity.Report`)都不准碰到 `Parity.Engine` 或 Playwright。報告型別、`ReportWire`、
  `FidelityScore`、`DiffRecord`/`BaselineComparer` 因此住在**零套件相依的 `Parity.Report`**
  (命名空間仍是 `Parity.Engine`);伺服器要用引擎的新東西時,先問它是不是報告契約的一部分,
  是才搬進 `Parity.Report`,不是就不准用。`RepoInvariantsTests` 沿 ProjectReference 檢查。
- **報告契約單一來源:`Parity.Report/ReportWire.cs`。** CLI 落地、serve API、Server 解析
  全對同一組 `JsonSerializerOptions`。兩個設定是契約的一部分，不是風格:
  **不設 `WhenWritingNull`**(null 欄位顯式輸出，消費端不必判斷 key 存不存在)、
  **`MaxDepth = 512`**(真實網站 DOM 30+ 層，每層 Children 佔 2 個 JSON 深度，預設 64 會炸)。
- **絕對 x/y 永遠不比。** 彈性版面裡它本來就會差，比了就是保證誤報，誤報就是失去信任。
  比的是尺寸／padding／spacing／字體／顏色(CIEDE2000 ΔE)／**相對**位置。
- **`Parity.Server.Data` 刻意沒有 Diff 表。** M4 實測:21 頁站一次 push 的逐條落差是
  36,058 列／9.95MB，而且**零讀者**——總覽與趨勢讀 `PageResult`，詳情頁從 gzip 原文重建。
  這是實測後拿掉的，不是忘了做(`Entities.cs` 結尾有留帳)。要加回來請先確認有讀者。
- **`0.0.0-dev` 是刻意的。** `parity version` 印 `InformationalVersion`，所以本機建置顯示
  `0.0.0-dev+<commit>`——一眼看得出不是發行版，而且 bug 回報裡直接帶著 commit。

## 地雷

### CI 步驟的順序有語意

`ci.yml` 的 `install-browser` **刻意排在 `dotnet test` 之前**:`SettleCaptureTests` 需要
真實瀏覽器，沒裝會**自己靜靜略過**——那條測的是量測正確性，靜靜略過等於沒驗。
調換順序不會有任何錯誤訊息，只會少驗一批東西。

### macOS 的 job 被取消,先確認是不是根本沒排到機器

`macos-latest`(Apple 晶片)的 job 會出現一種**跟測試失敗長得一模一樣、但日誌裡一個字都沒有**的紅燈:
`runner_name` 是空的、`steps` 是空陣列、`created_at` 等於 `started_at`,排了 10～17 分鐘之後
conclusion 變 `cancelled`,整個 run 變 `failure`。那是 GitHub 沒把機器配給它,一個 step 都沒跑。
2026-12-15 15:41～16:49 UTC 連續中了 5 個 job(4 個 run:#115 的分支、master 的推送、#116 兩次);
同一段時間 `macos-15-intel` 一次都沒中,缺的只有 Apple 晶片那個池子,githubstatus 全程 operational。

PR 頁面上看不出來(只寫 Cancelled),要查 API:

```bash
gh api "repos/{owner}/{repo}/actions/runs/<id>/jobs?per_page=100" \
  --jq '.jobs[] | select(.conclusion!="success") | "\(.conclusion) \(.name) runner=\"\(.runner_name)\""'
```

`runner=""` 就是這一種。**再查一次那個 job 的註記,GitHub 會直接說原因**:

```bash
gh api "repos/{owner}/{repo}/check-runs/<job_id>/annotations" --jq '.[] | "[\(.annotation_level)] \(.message)"'
```

```
[failure] The job was not acquired by Runner of type hosted even after multiple attempts
[notice] Due to capacity constraints, jobs targeting macOS arm64 runners may experience longer queue times.
```

**處理方式是 `gh run rerun <id> --failed`**,重跑通常一次就過(2026-12-16 的 #116 就是,重跑後 22 關全綠)。

⚠ **不要加 `continue-on-error`,也不要把 mac 那兩腳搬到別的 OS。** `test-matrix (macos-latest)` 的理由
寫在它上面那段註解(0.9.1 的教訓);`install-smoke (macos-latest, osx-arm64)` 斷言 `cornhsu.parity.osx-arm64`
這個包真的被挑中,RID 挑包只有在真的 osx-arm64 機器上才成立。XamlAudit 把它的 `platform: macos`
那一腳搬到 ubuntu,是因為**那一腳驗的是 artifact 交接、資料是合成的**,這裡沒有那個條件。

⚠ **更不要把「錯開」或 `concurrency:` 當成修法。** 2026-12-15 那次量過:拿到機器的 job 是 `Set up job`
在 **1 秒內**就開始、整個 job 1 分半到 2 分 13 秒跑完,而同一分鐘內另一支排了 15 分鐘什麼都沒拿到
(15:41:35 那支死掉、15:43:07 那支 1 分 36 秒就跑完)。所以**不是「排隊很長」,是要嘛馬上給、要嘛給不到**。
⚠ 容量確實不夠(GitHub 自己的 notice 就這麼寫),但**不夠的是 GitHub 全域的 arm64 池子,不是這個 repo 的額度** ——
   差別就在這裡:錯開我們自己的排程,對別人造成的排隊一點用都沒有。
ci.yml 確實沒有 `concurrency:`、被取代的 PR run 會一路跑完,但那是省分鐘數的另一件事。

⚠ **數證據要看 attempt 的 conclusion,不是只看 job 的。** 同一批裡 49588774703 attempt 1 的兩個 mac job
在**同一秒**結束、那次 attempt 的 conclusion 是 `cancelled`——那是有人按了取消再重跑,不是配不到機器。
只看 job 會把它算進去,把 5 次數成 7 次(實際發生過)。

### 每個平台一包:pack 綠不代表包是對的

NuGet 通路是一個指標包 `Cornhsu.Parity` + 九個平台包 `Cornhsu.Parity.<rid>`(單一套件到 2.1.0 已 244 MB,離 nuget.org 上限只剩幾 MB)。
**下面每一條改錯了 pack 都照樣綠**(0.9.1 就是 pack 綠、Windows 使用者裝了直接 `Driver not found`),所以
`scripts/verify-tool-packages.py` 看每個包的內容,CI 的 `install-smoke*` 真的裝,`ToolPackagePlatformTests` 守設定彼此對得上:

- **`PlaywrightPlatform` 每個平台要帶對。** `all` 只管沒帶 RID 的建置(`dotnet run`、測試輸出),**不能「優化」掉**,否則換台機器就沒有 driver。
  平台包依 RID 覆寫;Playwright 不認得的值會落回全收、又回到 240 MB,所以 win-arm64 是 `win`、`any` 與 musl 是 `none`。
  `Parity.Engine` 也要設 `none`,否則它帶的「建置機器平台」Node 會流進每個平台包(+45 MB)。
- **`UseAppHost=false` 不能拿掉。** 拿掉就變 `Runner="executable"`,Windows 上的啟動檔是 `parity.cmd`,bash 叫不到 `parity`,
  Action 每一步都是 bash,會全壞。官方文件沒寫,實驗第一輪 CI 才抓到。
- **不要裁剪、不要自帶 runtime。** 官方文件說平台包是 self-contained and trimmed,那是它的範例自己設的,不是 SDK 預設。
  裁剪:`check` 一讀設定檔就崩潰。自帶 runtime:每包多約 50 MB、.NET 的安全修補要等 Parity 重發、又會變成 `parity.cmd`。
- **`release.yml` 的 pack 不能帶 `--no-build`、不能 `dotnet nuget push *.nupkg`。** 平台包要各自建置;指標包要最後推,
  中間要等 nuget.org 查得到(臨時金鑰只活 1 小時,所以推指標包前重新登入)。
- **npm 的入口套件也要最後發,而且要等壓縮檔下載得到**(`scripts/publish-npm-packages.sh`)。子套件是選用相依,解析不到、下載不到 npm 都不報錯,裝完一執行才 exit 2,`npx` 還會把半成品留在快取。
  套件清單與 `/<版本>` 回 200 都不算數:2.3.1 實測它們 200 之後壓縮檔還 404。
- **平台清單可以加、不能減。** 拿掉一個,那個平台的使用者就裝不起來,而且 nuget.org 上的 ID 刪不掉。
  改清單要同步 `Parity.Cli.csproj` 與 `verify-tool-packages.py` 的 `EXPECTED_RIDS`(有瀏覽器的還有 `NODE_DIR`、ci.yml 的 `install-smoke`)。
- **`any` 與 `linux-musl-*` 不帶 Playwright driver。** 這些平台本來就跑不了要開瀏覽器的指令;`WebImplementationSource.NoDriverMessage`
  負責講清楚,exit code 跟單一套件時代一樣(`check` 這類 2、`install-browser` 1)。

### 新的比對項目先做成軟落差

2026-11-05 新增的 16 個屬性(文字、順序、對齊、行數、樣式、圖片)都是軟的:會列出、不扣分、不擋。**真實網站量過誤報,才逐項改成硬的**,改的時候 CHANGELOG 開頭標「升級必做」,統計協定 7.2 記版本。幾個不明顯的地方:

- **`DesignNode`、`Typography` 新欄位的 `JsonIgnore(WhenWritingNull)` 不能拿掉**:沒有值就不寫,既有快照才會逐位元相同(`SnapshotWireTests`)。舊快照讀到 null 就不比。
- **`ImageComparer` 不把 ImageSharp 的型別露給外面**:授權金鑰只對 `Parity.Engine` 有效,CLI 不能直接碰 Six Labors 的套件。
- **報告裡的字串不是工具寫的,不只頁面文字**:圖層名(Figma 的編輯者、快照頁面的 id)、route、selector、屬性名、report.json 與基準裡的字串都算。報告會貼成 PR 留言,所以進 Markdown 一律走 `MarkdownReport.Name`、`Word`、`Code`(程式碼區段是唯一擋得住 @ 提及的寫法),進主控台走 `ConsoleText.Safe`。**同一句話有兩個出口就分開組**:`ConsoleText.Safe` 只防控制字元,擋不住 Markdown;`MarkdownNote` 不收 string 就是為了這個(2.3.0 的 gate 訊息就這樣漏的)。`MarkdownInjectionTests` 把惡意字串放進每個欄位,報告新增欄位時要加進去。
- **Figma 欄位對應驗過一部分**(2026-11-06,真實回應的節錄在 `StyleDiffTests`):文字預設值、邊框、陰影、auto-layout 欄位、匯出 frame 都對。漸層方向、斜體與底線與大小寫的非預設值、每邊不同的邊框粗細還是照官方文件做的。真實回應存在本機 `.parity/figma-samples/`(gitignore),重驗不必再打 API。
- **看不見的不算**:隱形的陰影、透明的邊框、跟底色同色的邊框。這三個都是真實樣本才抓到的,自己寫的測試頁長不出來。
- **文字配對有三層,順序不能換**:元素自己的文字精確比對 → 放寬(空白、引號)→ 被行內元素拆開的整段文字(`TextIsInline`)。後兩層都要唯一才配,只在前一層完全對不到時才用。
- **匯出 frame 的圖片網址是別的網域**:token 只能送給 Figma 的 API,下載圖片不能帶(`FigmaImageExportTests` 守著)。

### 量測前的「定案」是幾何保證，不是等待

`SettleScript.cs` 走過兩次彎路(0.11.0、0.11.1)才收斂:凍結 transition 只保證不動，
不保證停在**最終狀態**;捲動觸發的進場效果凍結後會永遠停在第 0 格。等待也不行——
元素還沒被觸發時版面本來就是靜止的，「穩定」的條件在 callback 送達前就成立了。
現在的做法是 C# 端**把視窗高度暫時撐到整頁高**，讓 IntersectionObserver 必然全部觸發。
`wait(minRounds, …)` 的 `minRounds` **不能省**——那就是前兩版失敗的原因。檔案開頭的
註解寫了完整脈絡，改這塊之前先讀。

### 快照的探測擷取不能拍截圖

`parity snapshot` 會多載入頁面一次來實測隨機 id(純字母亂碼 `rkxvdnnzty` 這種，
字元啟發法認不出)。截圖字典是**後拍覆寫先拍**，所以探測擷取一律
`CaptureScreenshot = false`——否則「被凍結的那棵樹」與「參考截圖」來自不同次載入，
serve UI 的疊框會對不齊(`--stabilize` 從 0.13.0 起就有這個縫，1.1.0 一併補上)。

### 穩定 id 白名單:兩端規則必須一致

拍照端(`SnapshotCommand`)把實測穩定的 id 存進快照信封的 `stableIdAnchors`，
check 端(`ScanSession`)從快照讀出來傳進擷取。**只改一端 selector 就對不上、整批配不到。**
`CaptureScript` 的白名單閘 `null = 現行行為`，舊快照因此零破壞。

### 版控裡刻意缺席的檔案

- `samples/demo/parity.map.json` 與 `samples/demo/parity.baseline.db` **刻意不進版控**——
  demo 要保持「有未配對、要人工補」的教學情境。本機跑過 `parity map` 會生出來，
  **不要 commit**。也因此本機跑 demo 是 12/12 全配對，CI 上不是(ci.yml 的計數斷言以 CI 的 11/12 為準)。
- `.env`(裡面是 `FIGMA_TOKEN`)、`Parity網頁外殼規畫書.md`(含個人職涯脈絡的本機筆記)
  都在 `.gitignore` 裡，兩個都在 repo 根目錄，**不要 commit、不要貼進對外文件**。
- `.gitignore` 最後那條 `!npm/cornhsu-parity/bin/` 是反向規則:npm 主套件的啟動腳本是
  **原始碼**，不是建置產物。刪掉它，npm 包會少掉入口點。

### `verify-readme-facts.ps1` 的 `Occurrences` 不能省

每條事實都宣告了預期命中次數。少了這格，某天有人改寫 README 措辭、regex 不再命中時，
檢查會**安靜地變成「零項通過」**而不是報錯。regex 對不上時**修 regex，不要刪檢查**。

### action.yml 的 inputs 一律先進 env

`${{ }}` 是 shell 看到指令**之前**的字串替換。呼叫端只要把 input 接到不可信來源
(`version: ${{ github.event.issue.body }}`)，那段內容就變成 runner 上的指令。
所以每個 input 都先進 `env:` 再用 shell 變數引用。**不要為了短而改成內插。**

**只走 env 還不夠**(2026-10-22 修 #4 時踩到,審查實證):env 擋得住 shell 注入,擋不住**換行**。
`$GITHUB_OUTPUT`/`$GITHUB_ENV`/`$GITHUB_PATH` 是一行一筆,值裡帶 `\n` 就多出新的一筆——曾經可以先寫
`exit=0`、再用 heredoc 吞掉真正的 `exit=…`,讓 Enforce gate 讀到 0,還能指定上傳 runner 上的任意檔。
因此:
- 寫進這些檔案的值**不能來自 input**;目前只准 exit code(數字或常數 `exit=2`)與 `$HOME/.dotnet/tools`
  (`ActionYmlTests` 掃所有非註解行把關)。
- **所有可能被印出來的 input 都要擋換行**:工具的錯誤訊息常把參數原樣印出(parity 印 config/target、
  `dotnet tool install` 印 version),換行後的內容落在行首就成了 runner 會解析的 workflow command
  (`::error …`、`::add-mask::`)。現在 version、config、target 帶 `\r`/`\n` 都在交給工具之前就拒絕,
  拒絕訊息本身也不印 input。新增 input 時照做。
- **上傳路徑不能來自 step output**:check 步驟把報告複製到 `$RUNNER_TEMP/parity-artifact/`,Upload 只認那個固定目錄。
- **「關掉某件事」的 input 不能直接映射成 CLI 讀的環境變數**(2.1.0 的 `share-stats`):step 的 `env:` 會蓋過使用者在
  workflow 層設的同名變數,`PARITY_SHARE_STATS: ${{ inputs.share-stats }}` 會把使用者的 `PARITY_SHARE_STATS=false`
  蓋回預設的 `true`(=不表態)而照送。input 先進另一個名字(`PARITY_SHARE_STATS_INPUT`),只在要關的時候才 `export`
  (`ActionYmlTests` 實跑 bash 驗這件事)。
- **複製一個 repo 控制得到的路徑要防 symlink**:repo 可以 commit `.parity/report.json → /proc/self/environ`,
  `cp` 會把這一步的環境(含 `FIGMA_TOKEN`)複製進 artifact。只收一般檔案、檔案與所在目錄都不能是 symlink。

### 其他

- **`src/Parity.Engine/sixlabors.lic` 是 ImageSharp 的授權金鑰，故意放在公開 repo。** 3.2.0 起建置沒有金鑰就 error。
  這把是限定組件的社群金鑰(內容有 `Key=Assembly:`)，官方明寫可以公開；不限組件的金鑰與付費金鑰不能放進來。
  它只對組件名 `Parity.Engine` 有效，所以**改 Parity.Engine 的 AssemblyName、或讓別的專案直接引用 Six Labors 的套件，建置都會壞**
  (要用同一個信箱重新申請，把新組件名列進去；`RepoInvariantsTests` 擋著)。**有效到 2028-02-02，2027-11-04 起可以續期**，步驟在 RELEASING.md。
  金鑰只在建置時檢查，也不會進 NuGet 或 npm 的套件(`verify-tool-packages.py` 擋著)，所以使用者不需要。
  dependabot 只 ignore ImageSharp 的 major:升 major 要重新比對新舊版解出來的像素，是主動決定。
- ~~`Parity.Server` 的 `create-invite` 印出的邀請連結**硬寫 `http://127.0.0.1:4322`**。~~
  **已改(2026-10-26)**:管理指令與 web 端的邀請都先看 `Parity:PublicUrl`,沒設才退回本機開發位址/請求的 Host。
- **合併伺服器(2026-10-26):一台收 parity 與 XamlContrast 兩種報告。** `POST /api/runs` 依 `X-Parity-Tool` 分流
  (沒帶 = parity),`Run.Tool` 記是哪一種。**任何讀 run 的查詢都要先想「這裡該不該分工具」**:parity 的總覽、趨勢、
  「跟上次比」都限定 `Tool == parity`——同分支夾著一筆 XamlContrast 的 run 時,拿它的原文當 parity 報告解會炸
  (`ServerContrastEndpointTests` 釘住)。XamlContrast 的報告型別是 `ContrastIngest` 裡照它的
  `docs/report.schema.json`(schemaVersion 6)手寫的最小鏡像,**不引用 XamlContrast 的組件**(它沒發佈成函式庫,
  而且伺服器的參考圖只准到 `Parity.Report`);契約的對照組是 `tests/Parity.Tests/Golden/xamlcontrast.v6.json`
  (XamlContrast 對自己的 demo 實跑的輸出)——那邊的 JSON 加欄位不影響,改名或升 schemaVersion 要回來改。
  XamlContrast 的「跟上次比」在 `ContrastCompare`:比法照它的 `Baseline.Compare`(鍵 `file|element|fg|bg`、0.01 的容差),
  同樣是手刻的鏡像——**XamlContrast 遞增 `keyVersion`(改了產生鍵的方式)時這裡要一起看**:鍵的**欄位**沒變所以
  比法不必動,但要去 `ContrastCompare.KeyVersionOf` 加那一版的邊界(目前:1.6.0 起 = 2、之前 = 1,
  `0.0.0-*` 與讀不懂的一律 null,不猜)。沒加的話跨版本的兩筆 run 會冒出一整排假的「新增」與「修好」,
  而使用者的程式碼其實一個字都沒改;加了之後畫面換成「這兩筆的鍵不是同一種」那一句
  (`contrastChanges.ts` 的 `notes()`,比「工具版本不同」那句重——後者每個 patch 都會出現)。
  報告裡沒有 keyVersion,XamlContrast 只把它寫進 baseline 檔,所以只能照 `toolVersion` 推。
  `/changes` 依 run 的工具回兩種形狀(parity 的 `RunChanges`、XamlContrast 的 `ContrastChanges`),前端照 run 的 tool 讀。
- **部署相關的設定鍵**(`ServerSettings`):`Parity:PublicUrl`、`Parity:KeysDirectory`;容器映像預設
  `PARITY_SERVER_DB=/data/parity-server.db`、`Parity__KeysDirectory=/data/keys`。本機沒有 Docker,`Dockerfile`
  只在 CI 的 `docker-image` job 真的被建過——改 Dockerfile 或伺服器的專案結構時,推上去看那個 job。
  沒指定任何監聽位址時預設 `127.0.0.1:4322`,**`ASPNETCORE_HTTP_PORTS` 也算有指定**(官方映像預設帶它,
  只看 `urls` 的話容器裡會靜靜聽在 loopback)。
- `parity serve` 只綁 127.0.0.1，另外還擋 Host header(DNS rebinding)與 POST 的
  Origin(CSRF)。報告含站點結構與截圖——**不要為了「方便同事看」改成 0.0.0.0**;
  要給人看就是走 `parity push` 到儀表板。

## 技術債與留帳

- **相依漏洞:2026-11-04 實掃 0 個**(`dotnet list Parity.slnx package --vulnerable --include-transitive`)。
  `SQLitePCLRaw` 手動 pin 到 3.0.5 蓋掉 EF Sqlite 傳遞進來的 NU1903 版本,dependabot 每月盯著。
  - **3.x 線的安全修補到 2027-05-12**(官方公告:每個 major 在下一代首版後再維護 12 個月),在那之前要決定升不升 4.x。
    4.x 要 .NET 8+,官方列了 API 調整與解碼端的改動(ICC 轉換選項、JPEG 色彩正規化),升之前一定要比對像素;金鑰能不能沿用官方沒寫,要實測。
  - **ImageSharp 3.2.0(2026-11-04 從 3.1.12 升上來)** 修掉六個 GHSA(高:j3p4-wp97-rph4、j9gm-c75j-xc9q、jjfr-hcj7-qf5w、v76p-62qx-wwq2;
    中:wmxv-xphr-5c9g、gwg2-r3hj-4w44)。之前留在 3.1.12 時的逐條判讀見這段文字的 git 歷史。
  - **兩道防線升級後沒有拆**,因為它們不是只為這幾個漏洞:`ImageDesignSource` 只註冊 PNG/JPEG 解碼器(下一個解碼器的洞一樣碰不到);
    解碼後不留中繼資料(`SkipMetadata` 加上手動清 `IccProfile`,PNG 解碼器到 3.2.0 還是不理 `SkipMetadata`,實測過)。`ImageDesignSourceTests` 鎖住。
  - **升級要比對像素**:Parity 靠解碼出來的像素取色,解碼器一變量測就可能變,而 `ImageDesignSourceTests` 的雜湊只比同一版內的兩種解碼設定,抓不到跨版本的差異。
    3.1.12 → 3.2.0 比過:用 `LoadPixelsAsync` 解 518 張圖(18 張涵蓋各種格式的測試圖、500 張真實圖片),像素逐位元相同。下次升級照這樣比。
- **auto-name 通用名假配對**(ROADMAP 有完整留帳):「Content」這種通用圖層名會撞到
  無關頁面的 `#content`。尺寸合理性防線(面積比 >16 拒配)只擋得住量級差很多的;
  **`auto-container`(LCA 推論)不經這道防線**。要根治得上語意層，動工前先蒐集更多野生樣本。
- **CLI 沒有 Ctrl-C 處理,而且刻意維持現狀(2026-11-13 查證)。** `Program.cs` 沒有 `Console.CancelKeyPress`,
  主要指令(`check` / `lint` / `snapshot`)也沒有鋪 `CancellationToken`——只有 `McpServer`、`ScanSession`、
  `ServeCommand` 這些長駐型的有。
  - **不要照搬 PolyMigrate 的做法。** 那邊的 `Console.CancelKeyPress` 是**合作式取消**的一環:
    處理器設 `e.Cancel = true` 並觸發 cts,而整支 CLI 吃那個 token(`Cli.RunAsync(args, cts.Token)`),
    每個指令在下一個檢查點停下、乾淨回 130。這邊沒有那層鋪設,只掛處理器的話 Ctrl-C 會被吃掉而**沒有任何東西會停**——
    使用者按了沒反應,比現在更糟。要做就得先把 token 鋪過整個指令面,那是獨立的一件事。
  - **擔心的「孤兒瀏覽器行程」已經實測排除。** 跑 `parity snapshot`(headless,10 個目標)到一半,
    用 `Stop-Process -Force` 把 parity.exe 砍掉(比 Ctrl-C 更極端,完全沒有收尾機會),
    剛啟動時砍與第 8 秒砍各試一次:**兩次都在 2～3 秒內 Chromium(4 個行程)與 driver node 全部自己消失**。
    Playwright 的 driver 會在父行程死掉時收掉自己開的瀏覽器,`WebImplementationSource.DisposeAsync` 沒跑到也不會留東西。
  - 所以現狀的唯一代價是 Ctrl-C 的結束碼不好看(Windows 上 0xC000013A),而 CI 一律讀成失敗——是安全的方向。
    npm 啟動腳本因此也**不要**加 PolyMigrate 那個 `process.on("SIGINT", () => {})`:它的前提是子行程會自己乾淨收尾回 130。
- `Parity.Server.Data` 目前是 SQLite。**2026-10-26 決定部署也維持 SQLite、單一實例**(備份是一個檔、
  登入序列化只在單一行程內剛好成立、migrations 不必重生);要多實例時再換供應商(PostgreSQL 之類),
  屆時 migrations 重生、登入序列化改到 db 層——已知的一次性成本。

## 開工慣例

- **動這個 repo 任何檔案，都要先看 `nuget-packages` skill。**
- **雲端工作階段開的 PR(分支 `claude/*`)合併前要自己看一次資料流向**:本機的推送安全審查看起來不會跑在它們身上,而且它只看改動的那幾行(2.3.0 的 Markdown 注入來自 #68,發版時前移 `v2` 那一推才第一次被審到)。新字串會進哪些出口(主控台、Markdown、JSON、UI),要逐一想過。
- **修一個 repo 的安全問題,其他 repo 也看一次**:XamlContrast 2026-10-22 修過同一類問題,沒有帶回 Parity。
- 收尾:動了 console 輸出或加了測試 → 跑 `verify-readme-facts.ps1`;
  動了功能面 → **兩份 README 一起改**(英文是主檔，`README.zh-Hant.md` 不能漂);
  重大決策記進 CHANGELOG／ROADMAP，workaround 留技術債帳。
- 這個專案的野生實查(`docs/野生實查-*.md`)有紀律:**樣本必須包含非作者的網站與設計檔**。
  路線 A／B 的 11 個發現沒有一個能在自家 dogfooding 樣本上量出來。要驗新的量測規則，
  別只拿 `samples/demo` 跟 cornhsu.com 試。
- `parity check` 走真瀏覽器，沒有 headless 以外的替身——量測相關的改動，
  編譯過與單元測試綠**都不等於量得對**，要真的對一個頁面跑一次看數字。
