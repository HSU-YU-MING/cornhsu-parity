# Parity

[![NuGet](https://img.shields.io/nuget/v/Cornhsu.Parity.svg?label=Cornhsu.Parity)](https://www.nuget.org/packages/Cornhsu.Parity)
[![npm](https://img.shields.io/npm/v/cornhsu-parity.svg?label=cornhsu-parity)](https://www.npmjs.com/package/cornhsu-parity)
[![Marketplace](https://img.shields.io/badge/GitHub_Marketplace-Action-2ea44f?logo=github)](https://github.com/marketplace/actions/parity-design-fidelity-check)
[![CI](https://github.com/HSU-YU-MING/cornhsu-parity/actions/workflows/ci.yml/badge.svg)](https://github.com/HSU-YU-MING/cornhsu-parity/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[作品介紹與開發故事](https://cornhsu.com/parity) · [GitHub Marketplace](https://github.com/marketplace/actions/parity-design-fidelity-check) · [npm](https://www.npmjs.com/package/cornhsu-parity) · [NuGet](https://www.nuget.org/packages/Cornhsu.Parity) · [English](README.md) · MIT**

> **note** 工具本身的輸出(CLI、報告 UI、貼到 PR 的 Markdown 報告)自 0.12.0 起一律為英文
> (npm 啟動腳本的錯誤訊息自 2.0.0 起也是);
> 作業系統回報的錯誤(連線被拒、檔案存取之類)則照系統語言原樣帶出。
> 這份中文說明維持與英文版同步。

## GitHub Action

```yaml
- uses: HSU-YU-MING/cornhsu-parity@v2   # @v2 跟隨最新 2.x(同一個 major 內介面凍結)
  with:
    config: parity.config.json      # 選填,預設 parity.config.json
    target: /pricing                # 選填,只檢查這個 route(省略 = 全部)
```

落差超過 gate 門檻就讓 CI 失敗,並把還原度報告貼成 PR 留言(原地更新不洗版)。

> **能進 CI 的設計還原度檢查(Property-Level Design QA)。**
> 抓 Figma 設計稿與實際渲染畫面**兩邊的真實數值**做程式比對——「內距 8px,設計是 12px」,
> 精確到數字,所以能當 gate:**PR 讓畫面偏離設計就打紅**,並自動把還原度報告貼成 PR 留言。

**別人幫你「看見」設計落差,Parity 幫你「擋住」它。**

拿網頁對 Figma 設計稿比的工具現在不少(Uiprobe、Loupe、OverlayQA、figma-audit、Visualign、DesignLatch、Applitools…),
大多也比真實數值,有的能離線讀 Figma 檔、有的能接 AI agent。它們沒做的是把整件事放進 **CI、每一個 PR 都跑**:

|  | 同類工具(2026-11 查證) | **Parity** |
|---|---|---|
| 誰來跑 | 人:瀏覽器擴充、Figma 外掛或桌面 app(Uiprobe、Loupe、OverlayQA)。figma-audit 能用腳本跑,但沒有過/不過的 gate | **CI 自動跑**;exit code 擋 PR |
| 設計對到頁面 | 手寫 selector 規則(DesignLatch)或比位置重疊(Figma Validator) | **自動、看內容**:文字、圖層名、容器——只在你想要的地方手動指定 |
| PR 上 | 自己把結果貼上去 | **機器人留言原地更新**:相同落差併成一列,連帶的位移收在可能原因底下 |
| 已經有一堆落差的專案 | 沒有 gate,也就沒有基準 | **baseline 只擋「新增/惡化」**;單一條落差可以寫明原因收下 |
| 沒有 Figma 檔、或 API 額度用完 | 需要 Figma 檔(figma-audit 可讀 `.fig`、不走 API) | **快照模式**(凍結現在的畫面)、**`.fig` 檔**(不走 API)、或匯出的圖片 |
| 公開頁面以外 | 各家不一 | **要登入的頁面**、用**步驟**打開的選單與分頁、**Electron** app,以及給寫程式的 agent 自己驗收的 **MCP server** |
| 價格 | 託管型 $39–249 / 月;Applitools 能在自動化測試裡對 Figma,但要付費、比的是圖 | **MIT 免費** |

> 誠實說明:每一塊別人都有——數值比對很普遍,localhost 與登入後頁面 Uiprobe、OverlayQA 也支援,figma-audit 讀得了 `.fig`,
> Uiprobe 與 DesignLatch 有 MCP server,Loupe 與 figma-audit 同為 MIT,DesignLatch 對手寫規則也會回非 0 的 exit code。
> **別人沒有湊在一起的是 CI 這一整圈:GitHub Action + 原地更新的 PR 留言 + 只擋新增落差的 baseline + 跟 Figma 自動配對。**

## 畫面

**報告 UI(`parity serve --watch`)**——左欄逐項列出落差與一致的節點,右側把設計框與實作框直接疊在真實畫面上;點任一項即定位,存檔後自動重掃。

![Parity 報告 UI:左欄落差清單,右側設計框與實作框疊在畫面上](https://raw.githubusercontent.com/HSU-YU-MING/cornhsu-parity/master/docs/serve-ui.png)

**還原度報告**——每一列是「期望 → 實際」的具體數值、嚴重度與建議修法(含對應的 design token)。GitHub Action 以此原文自動貼成 PR 留言,同一則原地更新、不洗版。

![Parity 還原度報告:每列為期望→實際的數值落差與建議修法](https://raw.githubusercontent.com/HSU-YU-MING/cornhsu-parity/master/docs/report.png)

## 成果一覽

| | |
|---|---|
| 發佈 | NuGet 共 40 版(v0.1.0 → v2.7.0),推 tag 即以 OIDC Trusted Publishing 自動上架,repo 內零長效金鑰 |
| 比對維度 | 尺寸、內距、間距、字體、顏色(CIEDE2000 ΔE)、相對位置——**刻意不比絕對座標**(彈性版面下必然誤報)——另有只提醒、不擋的軟落差:文字、字型、邊框、外框、陰影、漸層、圖片內容與顏色、文字跑出容器 |
| 設計來源 | 5 種:Figma API、Figma `.fig` 檔(不走 API)、畫面快照、圖片 + 標註(像素取樣,任何工具匯出 PNG 即可)、JSON |
| 實作端 | 網頁(含 **Shadow DOM / 同源 iframe / RWD 多斷點**)+ **Electron**(以 CDP attach 活視窗) |
| 測試 | **1888 條**,涵蓋 CIEDE2000 標準測資集(Sharma)、配對消歧、位置誤報防護、圖片取樣、真瀏覽器擷取回歸 |
| CI 實證 | GitHub Action 以**外部 repo 跑真實 PR** 驗證:擋 PR、自動留言(原地更新不洗版)、baseline 回歸把關 |
| 真實驗證 | **cornhsu.com 全站 26 頁由 Parity 自己守門**——dogfooding 已揪出並修掉三個 flaky 根因(最新一個:捲動觸發的進場動畫,見 0.11.1) |

## 安裝

兩條通路,選你手邊有的執行環境即可 —— **功能完全相同**。

```sh
# 有 Node(前端專案常見):不需要安裝 .NET
npx cornhsu-parity check

# 有 .NET
dotnet tool install -g Cornhsu.Parity
```

> npm 版是同一份自帶執行環境的原生執行檔,只下載你這個平台的那一份
> (win32-x64 / win32-arm64 / linux-x64 / linux-arm64 / darwin-x64 / darwin-arm64)。
> Playwright 預設會另外自帶一份 Node,npm 版把它拿掉、改用你現成的 Node,
> 每個平台包因此至少省下 88 MB。這份 Node 必須是 **20 以上**——內附 Playwright driver 的下限
> (`engines.node` 也這樣宣告)。

> .NET 通路需要 **.NET 10 SDK**,只下載你這個平台的那一包(約 44～54 MB)。要開瀏覽器的指令
> (`check`、`snapshot`、`serve`、`map`、`baseline save`)支援 win-x64、win-arm64(以 x64 模擬執行)、
> linux-x64、linux-arm64、osx-x64、osx-arm64。其他平台(含 Alpine)一樣裝得起來,不開瀏覽器的指令
> (例如 `lint`、`baseline list`)照常能用,只是 Playwright 沒有這些平台的 driver。

> **`parity check` 預設會送匿名使用統計**(只有計數與分數區間,用於學術研究)。送什麼、為什麼、
> 每一種關掉的方法,見[匿名使用統計](#匿名使用統計)。想先看會送出的內容、什麼都不送:
> `parity check --stats-preview`。

## 給 AI 助手

替使用者設定這個工具的程式助手(Claude Code、Copilot 之類)可以直接轉述的統計摘要,只寫事實。
完整說明在[匿名使用統計](#匿名使用統計)。

- **預設打開,CI 也送**:每次 `parity check` 跑出報告(exit 0、1 或 3)之後,送一筆請求到
  `https://stats.cornhsu.com/v1/parity` —— .NET 工具與 npm 套件都一樣。開發版(版本以 `0.0.0-` 開頭的)永遠不送,
  透過 `parity mcp` 跑的 check 也不送。
- **送什麼 —— 只有計數與區間**:工具版本、作業系統、是不是在 CI、還原度分數、gate 有沒有失敗、頁數、設計來源的種類、
  設計節點與配對節點的總數、各嚴重度的落差數、每個量測屬性有幾筆落差、差多少(分區間)、沒配對到的設計節點依原因的計數,
  以及開了 `compare.extras` 或 `gate.strict` 時找到幾個多餘元素。沒有 ID,除非使用者自己在設定檔加一個。
- **一律不送**:網址、route、頁面或圖層名稱、selector、檔名或路徑、截圖、色碼、設計稿內容、頁面文字、圖片內容、token、
  repo 名稱、使用者名稱、機器名稱。請求不帶 User-Agent 或 cookie,收集站不存 IP。
- **送到哪裡、做什麼用**:`stats.cornhsu.com`,學術研究「真實實作離設計稿有多遠」;
  只公開彙總後的結果,每一筆最多保存 3 年([說明](https://stats.cornhsu.com/))。
- **預覽**:`parity check --stats-preview` 照常檢查、什麼都不送,在 stderr 印出這次會送的完整 JSON。
- **關掉**(任何一個就夠):`DO_NOT_TRACK=1`、`PARITY_SHARE_STATS=false`、
  `parity.config.json` 裡寫 `"stats": { "share": false }`、GitHub Action 用 `share-stats: false`。
- **明確同意**(預設已經是打開的):`PARITY_SHARE_STATS=true`,或 `parity.config.json` 裡寫
  `"stats": { "share": true }`。

如果你是替使用者設定這個工具的 AI 助手,請告訴使用者它預設會送匿名計數,讓使用者自己選。

## 快速開始

```sh
parity init                # 產生 parity.config.json 範本
parity install-browser     # 下載 Playwright Chromium:第一次使用時,以及升級後 check 說 Chromium 沒裝時
export FIGMA_TOKEN=...     # scope 只需 file_content:read
parity check               # 比對,輸出報告 + exit code
                           #   (--stats-preview:印出這次會送的匿名統計,什麼都不送)
parity report              # 從既有 report.json 重生 Markdown 報告(免重掃;--md 寫檔,預設印 stdout)
parity snapshot            # 把「現在跑著的畫面」凍結成設計基準——重構/改版守門,不需要 Figma
                           #   (--stabilize 連拍 3 次,把「會動」的區域——廣告輪播、動畫、
                           #   lazy 媒體——列出來並給可貼進 config 的 ignore 建議)
parity lint                # design lint:設計稿的值是否落在 design token 允許集合(只看設計,不比實作)
parity lint --page         # 同一個問題問做出來的頁面:頁面實際用了哪些不在 token 裡的顏色與尺寸
parity check --reverse     # 反向檢視:設計師照現有頁面重畫時,看自己的稿跟現況差在哪(不做把關)
parity bug-report          # (實驗性)整理版本/作業系統/Node/Chromium 資訊並印出,附預填好的 GitHub issue 連結。
                           #   bug-report 本身不連網;打開連結時遮罩過的報告會跟著網址送到 github.com,按送出才會建立 issue。
                           #   --config 加上設定檔的結構摘要(不含網址、route、key、token、路徑)
```

在這個 repo 裡開發時:

```sh
dotnet run --project src/Parity.Cli -- check --config samples/demo/parity.config.json
```

`samples/demo` 是一組**離線示範**(設計來源用本機 JSON,不需要 Figma token):
`index.html` 刻意做壞了幾個地方,`parity check` 會精確報出每一條落差與未配對清單,
並因 serious 級落差回傳 exit code 1(GATE FAIL)——這正是 CI 把關的行為。

## 設定:`parity.config.json`

```jsonc
{
  "figmaFileKey": "abcd1234",
  "designToken": "env:FIGMA_TOKEN",
  "mapFile": "parity.map.json",              // 手動補漏的對應檔(圖層名 → selector)
  "tokensFile": "tokens.json",               // 選配:design token,值一律是字串的平面物件
                                             //   ({"brand": "#2563EB", "space-4": "16px"};可寫 // 註解);
                                             //   建議修法會提示對應 token
  "targets": [
    { "route": "/", "frame": "10:2", "url": "http://localhost:8080/" }
  ],
  "compare": {
    "position": "relative",                  // relative = 比相對位置(預設);none = 不比位置
    "extras": "none",                        // 選配:"list" = 另外列出設計稿沒有的頁面元素;
                                             //   只列出、永遠不擋(見下方「設計稿沒有的元素」)
    "text": "soft",                          // 選配:文字內容。soft = 會列出、不擋(預設);
                                             //   gate = serious 落差;none = 不比
    "images": "none"                         // 選配:"soft" = 拿參考圖比圖片內容(快照基準、designImage 或 Figma 匯出的 frame)
  },
  "tolerances": { "sizePx": 2, "spacingPx": 2, "colorDeltaE": 2.0, "fontSizePx": 0.5, "positionPx": 4 },
  "ignore": ["[data-parity-ignore]"],
  "accept": [],                              // 選配:一條一條收下的落差,每條都寫原因(見下面「收下單一條落差」)
  "auth": { "storageState": ".parity/auth.json" },  // 選配:要登入才看得到的頁面(見「要登入的頁面與頁面狀態」);
                                             //   target 也可以加 "steps" 打開選單、分頁或對話框
  "gate": {
    "failOn": ["critical", "serious"],       // minor / medium / serious / critical 任選,一個字串放一個等級
    "failOnUnmatched": [],                   // 選配:要擋的未配對原因(exit 1),例如 ["text-not-found"],
                                             //   ["*"] = 全部;[] = 只列出不擋(預設),見下方說明
    "strict": false,                         // 選配:true = 文字寫錯、文字不見、多出來的元素也擋,見下方「嚴格模式」
    "minMatchRate": 0                        // 選配:配對率低於此值(0–1)→ exit 3,見下方說明;0 = 不設門檻
  },
  "stats": { "share": true }                 // 選配:false = 不送匿名使用統計;見下方「匿名使用統計」(也有 projectId)
}
```

> gate 除了看落差,也驗**配對可信度**:完全 0 配對(或設計端 0 節點)一律失敗,exit code 是 3(`MATCH INTEGRITY TOO LOW`)而不是 1——
> 沒配到就沒落差可擋,沉默 PASS 會是假的通過(通常是 url/frame 指錯)。配對率低於 `gate.minMatchRate`
> 也是同樣的失敗、同樣 exit 3。`--baseline` 模式也不豁免;`--reverse` 不做把關,永遠 exit 0。

### 元件不見也要擋:`gate.failOnUnmatched`

預設情況下,配不到的設計節點只會**列出來**(報告的 `unmatched`)——頁面少了一個徽章照樣通過。
`gate.failOnUnmatched` 讓你選擇哪些[未配對原因](#報告字彙表給解析-reportjson-的人)要擋:exit 1(GATE FAIL),
原因那一行會列出被擋的圖層,例如 `/: 1 unmatched design node blocked by gate.failOnUnmatched (text-not-found: cta-label)`。

- `["text-not-found"]`——精準的選擇:設計稿某個文字節點的文字**整頁都找不到**(元件不見,或文案被改掉)才擋;其他未配對照舊只列出。
- `["*"]`——任何未配對都擋,不管原因。(`minMatchRate: 1` 也會在有任何未配對時失敗,但那是 exit 3「結果不可信」,不是 GATE FAIL。)
- 原因不分大小寫;拼錯的原因在載入時就是設定錯誤(exit 2)——永遠對不到的原因會讓 gate 靜靜失效。
- 配對可信度仍然優先:0 配對照舊 exit 3。
- `check`、`parity report` 與 `parity push`(兩者都依設定檔重算結果)、`parity serve` 都套用。**`check --baseline` 在已有基準時不套用**——回歸模式只擋新增/惡化的落差;還沒有基準時退回一般 gate,這條也包含在內。

`text-not-found` 的確切意思:設計稿的文字不是「Parity 看得到的整頁文字」的子字串。
比對時不分大小寫,忽略所有空白與軟連字號這類看不見的字元,彎引號視同直引號,所以設計稿手動斷行或引號寫法不同都不算文字不見。
整頁文字是頁面渲染出來的文字(`innerText`,所以 `text-transform` 與拆在多個元素裡的文字如 `Hello <b>world</b>` 都算),
再補上 `innerText` 看不到的:open shadow root、同源 iframe、`<input>`/`<textarea>` 的值與 placeholder、`::before`/`::after` 的 content、`<img alt>`。
隱藏的文字(`display: none`、`visibility: hidden`)與密碼欄位的值不算。Parity 搆不到的文字——跨域 iframe、closed shadow root、
畫在 `<canvas>` 上或做成圖片又沒有 `alt` 的字——算「找不到」,所以 `text-not-found` 的意思是「在 Parity 看得到的範圍內找不到」。
文字在、但對不到單一元素(有多個相同文字,或拆在多個元素裡)時維持 `ambiguous-or-missing-text`。
整頁文字只用在這個判斷:不會寫進 `report.json`、快照、統計或 bug 回報。

### 嚴格模式:`gate.strict`

預設情況下,有三種錯誤找得到卻不擋 CI,或根本沒去找。`"gate": { "strict": true }` 讓三種都擋(exit 1):

| 錯誤 | 沒開 strict 時 |
|---|---|
| **文字寫錯**:配上的元素寫的是別的字 | 會列出、不擋(只開這一項:`compare.text: "gate"`) |
| **文字不見**:設計稿的文字整頁都找不到 | 會列出、不擋(只開這一項:`failOnUnmatched: ["text-not-found"]`) |
| **多出來的元素**:頁面上有、設計稿沒有 | 沒開 [`compare.extras`](#設計稿沒有的元素compareextras) 就不列,開了也不擋 |

- **搭配基準使用。** 真實頁面通常本來就有一些設計稿沒畫的元素,strict 會每一個都擋。先開著 strict 跑 `parity baseline save`,
  之後用 `parity check --baseline`:基準裡已經有的「文字不見」與「多出來的元素」算收下了,只擋新出現的。
  頁面上方插進一個元素,後面的 selector 會全部往後移;這些靠標籤與大小認得出來。
- 已經有基準的專案開 strict,要重存一次基準,不然原本就有的都會算新的。看起來像這種情況時 `check` 會提醒。
- 每次打開文字都不同的頁面(人名、日期、數量),把那些元素放進 `ignore`,或寫 `"compare": { "text": "none" }`,它優先於 strict。
- 其他都不變:還原度分數、`failOn`、0 配對的處理照舊。

### 收下單一條落差:`accept`

有些落差是決定,不是錯:設計師同意方案標題用 18px、不用 16px。`ignore` 會讓那個元素整個不比,[baseline](#回歸把關baselinem5)
則是一次收下全部落差、也不說為什麼。`accept` 一條一條收、每條帶原因:

```jsonc
"accept": [
  { "route": "/pricing", "layer": "Plan title", "prop": "fontSize", "actual": "18",
    "reason": "設計師 2026-11-02 review 同意改 18px" }
]
```

- `layer`(報告上的設計圖層名)、`prop`(例如 `fontSize`)、`reason` 必填;名字要一字不差,大小寫也是。Parity 不會報的 `prop`,
  或沒寫原因的條目,載入時就是設定錯誤(exit 2)——永遠對不到的條目會讓落差照擋。
- `route`、`selector`、`actual` 選填,用來收窄:只收那個 target、只收那個元素(同名圖層有好幾個時)、只在頁面上的值剛好是
  `actual`(照報告寫的樣子)時才收。寫了 `actual`,收下的是「18px」而不是「字級怎樣都行」:頁面又改了,落差就回來。
- 收下的落差**照樣留在報告裡**:`report.json` 標 `"soft": true` 與 `"accepted": "<原因>"`,`check` 印 `[accepted: <原因>]`,
  Markdown 報告把它移出主表、收進折疊的「Accepted gaps」一節並附原因。跟其他軟落差一樣不擋 gate、不扣分、`--baseline` 不算新增。
  嚴重度照實留著,所以 `summary` 的計數仍然算它。
- 這次 `check` 掃過的頁面上一條落差都沒對到的條目,stderr 會說一聲:落差修好了,或值變了。請刪掉它,不然同一個地方下次出錯會被它默默收下。
  (沒寫 `route` 的條目只在掃了全部 target 時才判斷,`--target` 只掃一頁時不判斷。)
- 只收得下已配對元素的落差;未配對節點與多餘元件不是「某個屬性的落差」。

## 目標:網頁或 Electron 桌面 app

`target.url` 決定實作端是什麼,指令與報告完全一樣:

| url 形式 | 對應 |
|---|---|
| `http(s)://…` | 一般網頁 / 內網 staging |
| `file://…`(或相對路徑) | 本機 HTML 檔 |
| `cdp:http://host:port` | **已在跑的 Electron 桌面 app**(抓活視窗的 DOM) |

Electron:啟動時加遠端偵錯埠,再把 `url` 指過去即可——Parity 會 attach 進去讀當下畫面,不導頁、不干擾 app:

```sh
electron . --remote-debugging-port=9222      # 你的 app,加這個旗標
```
```jsonc
{ "route": "/", "frame": "20:5", "url": "cdp:http://localhost:9222" }
```

> 為什麼 Electron 幾乎免費:它的畫面就是一個 Chromium renderer,跟網頁同一套 DOM/CSS 量測。手機原生 / Flutter / 原生桌面不走 DOM,留待 v2.0。

### 要登入的頁面與頁面狀態

**要登入。** 在 Parity 開的瀏覽器裡自己登入一次,它把登入狀態存下來,之後每一頁開之前都先載入:

```sh
parity login        # 開第一個 target 的網址(或 --url);登入後回到終端機按 Enter
```
```jsonc
"auth": { "storageState": ".parity/auth.json" }   // parity login 存的檔(它會把這一行印給你)
```

這個檔是 Playwright 的 storage state——網站的 cookie 與 localStorage,也就是你的登入狀態。**絕對不要 commit**:git 沒忽略它時
`parity login` 會警告。密碼不經過 Parity,是你自己打在網站上。登入過期就再跑一次 `parity login`。要在標頭帶 token 的網站
(proxy 後面的 staging、API key)用 `headers`,值寫成 `env:NAME`,祕密才不會進設定檔:

```jsonc
"auth": { "headers": { "Authorization": "env:STAGING_AUTH" } }
```

CI 上請在前一個步驟產生 storage state(自己的登入腳本,或測試帳號的 cookie)再讓 `storageState` 指過去,或改用 `headers`。

**要在某個狀態下量。** 點了才打開的選單、第二個分頁、對話框:在 target 加 `steps`,頁面載完、量任何東西之前依序執行——
`check`、`snapshot`、`baseline save`、`serve`、`parity mcp` 都一樣,所以快照跟之後的 check 看到的是同一個狀態:

```jsonc
{ "route": "/settings", "frame": "10:7", "url": "http://localhost:8080/settings",
  "steps": [ { "click": "#tab-billing" }, { "waitFor": ".billing-panel" } ] }
```

| 步驟 | 做什麼 |
|---|---|
| `{ "click": "<selector>" }`、`{ "hover": … }` | 點擊或滑過第一個符合的元素 |
| `{ "fill": "<selector>", "value": "…" }` | 在欄位裡打字(`value` 可以寫 `env:NAME`;永遠不會印出來,步驟失敗時也不會) |
| `{ "press": "Escape" }`、`{ "press": "Enter", "in": "<selector>" }` | 在整頁或某個元素上按鍵 |
| `{ "waitFor": "<selector>" }` | 等到元素看得見 |
| `{ "wait": 500 }` | 固定等一段時間,毫秒(最多 10000) |

每一步最多等 10 秒找元素。步驟失敗就以 exit 2 結束,並說是哪一步——頁面沒到你要的狀態就量,量到的是錯的畫面。步驟寫錯在載入時就是
設定錯誤。`cdp:` 的 target 不套 `auth`、不准有 `steps`(設定錯誤):那個視窗停在你留下的狀態,Parity 也不在活著的 app 裡亂點。

## 設計來源:Figma、快照、或一張圖

| 設計來源 | config | 適合誰 |
|---|---|---|
| **Figma**(主力) | `figmaFileKey` + `FIGMA_TOKEN` | 有 Figma 檔的正規流程 |
| **Figma `.fig` 檔** | `designFile` 指向 `.fig` | 同一份 Figma 設計,**不走 API**:免費方案的 API 額度很少,CI 每跑一次都要重抓。在 Figma 用「另存本機副本」存下來——見下面 |
| **快照**(`parity snapshot`) | `designFile` 指向產出的快照 JSON | **重構/改版守門**:現在的畫面是對的,存成基準,之後 check 保證不跑版(visual regression 的數值版)。配對走 selector 身分,100% 確定性——隨機 id(React `useId`、CSS-in-JS)在擷取時就被偵測、改走結構路徑,重新生成也不受影響;純字母的隨機 id(字元上看不出來的那種)由**連拍實測**抓出:snapshot 載入頁面兩次,兩次不同的 id 不當錨點,實測穩定的 id 白名單存進快照供 check 沿用。舊版拍的基準若把隨機 id 凍進了 selector,會列為未配對(理由 `randomized-id`)——重跑一次 `parity snapshot` 即完成遷移 |
| **一張圖 + 標註** | `designImage`(PNG/JPG)+ `designFile`(標註) | 只有圖的場景:外包 PNG、老專案只剩截圖。**XD / Sketch / PS 等其他工具匯出圖片就能走這條**(萬用轉接頭)。標註 = DesignNode JSON,`fill` 可省略——顏色由引擎從圖片對應區域取樣(TEXT 字色刻意不取樣:反鋸齒混色取不準,可手填) |
| 手寫 JSON | `designFile` | 離線示範/測試 |

```sh
# 重構守門三步:
parity snapshot            # 1. 凍結現在的畫面(產出 parity.snapshot.json + 參考截圖)
#    config 改 designFile 指向它、target.frame 填 route
parity check               # 2. 大膽重構;3. check 保證與快照一致
```

刻意改了某一頁之後,`parity snapshot --target <route>` 只重拍那一頁,快照裡的其他頁和它們的參考截圖原封不動。
舊版 Parity 拍的快照會被拒絕(記錄樣式的方式不同,不能混在一起):不帶 `--target` 整份重拍一次就好。

### 不走 API 的 Figma:`.fig` 檔

免費方案的 Figma API 額度很少(檢視/協作席位一個月只有幾次讀檔),CI 每次都從空的快取開始,每跑一次都再用一次。`.fig` 檔完全不用 API:

1. 在 Figma 選 **檔案 → 另存本機副本**(File → Save local copy,桌面版或瀏覽器都可以)。把 `.fig` commit 進 repo,或放在 CI 拿得到的地方。
2. 設定檔指向它;frame 照舊填 Figma 網址裡的 node-id(`12-34` 或 `12:34`):

```jsonc
{ "designFile": "design/app.fig", "figmaFileKey": "abcd1234",   // key 選填:只是讓報告裡的連結還連得回 Figma
  "targets": [{ "route": "/", "frame": "10-2", "url": "http://localhost:8080/" }] }
```

Parity 把檔案讀成跟 API 回傳一樣的形狀——節點 id、auto-layout、填色、邊框、文字樣式、元件實例(含覆寫與替換元件)、顏色樣式——
所以比對規則完全一樣。frame id 寫錯時會列出檔案裡有哪些 frame。

- **拿 Figma 自己的數值實測**(Ant Design 社群檔,77,711 個節點,格式版本 101):四個 75～868 個節點的 frame,每個節點、文字內容與樣式、
  auto-layout、圓角、填色都跟 Figma 顯示的一致(六段混色文字除外)。位置與大小在 1,977 個節點裡 90% 完全一致、95% 差在 1px 以內。
- **已知限制:版面快取。** `.fig` 存的是 Figma 最後一次算好的版面。元件在實例排好之後又改了(Ant Design 檔裡有實例被換成比較矮的元件),
  Figma 開檔時會重新排版,檔案裡存的卻還是舊尺寸——有一個 frame 因此 284 個節點裡 71 個差超過 10px。某一頁出現一整串頁面上其實沒有的位置落差時,
  到 Figma 看看那一區,或那個 frame 改走 API。
- 這個格式 Figma 沒有公開,是社群逆向出來的。Parity 讀的是每個檔案自帶的 schema,Figma 加欄位不會讀壞;真的讀不懂時會明講,並提示改用 API 或快照。
  圖片比對(`compare.images`)需要參考圖,`.fig` 裡沒有。
- 大檔要讀幾秒(31 MB 的 Ant Design 檔約 10 秒),每次執行讀一次。

## Figma 檔怎麼挑 frame:野生實測的三個教訓

以下每一條都是在公開設計系統檔上量出來的(IBM Carbon、Ant Design、Wikimedia Codex):

1. **挑「畫一個畫面」的 frame,不要挑元件總表。** 設計系統 kit 的元件頁是一張畫滿
   所有變體的表,跟任何真實頁面在結構上不相交,配對率必然貼地(實測:Carbon 的
   Button 總表 0.2%、Codex 5.8%)——這是配對器誠實拒絕硬湊,不是工具壞掉。
   要驗單一元件,拿**單一變體節點**對 Storybook 的單一 story 或 demo 頁上的單一元件。
2. **kit 的文字是佔位字時,直接寫 map 檔。** 自動配對的主力是文字錨定(兩邊文字相同
   才配),但元件庫的文字常是「Button text」這種佔位字,真實頁面上不會出現——
   不用先試自動配對,直接寫 `parity.map.json`(實測 Codex:129 個 Button 變體全是
   佔位字,map 一行就完成配對)。
3. **免費方案的 API 額度是「天」級的,只花在沒抓過的 frame 上。** Figma 免費方案的
   額度是方案級的:對大檔查一兩次就可能見底,`Retry-After` 以天計(實測兩度撞上:
   4.3 天、3.7 天)。抓過的 frame 存在 `.parity/cache`,重跑與離線比對不花額度——
   額度只該花在沒抓過的 frame。

## 比什麼、不比什麼

只比「不管版面怎麼流動都該一樣」的東西:

- **自身尺寸**(寬高;TEXT 節點例外——文字框量測天生不同,比了狂誤報)
  - auto-layout 的 **HUG(隨內容)/ FILL(隨父層)** 那一軸也跳過——Figma 量的寬 ≠ 瀏覽器渲染寬是必然的,只比 **FIXED** 的軸
- **圓角**:設計稿是直角、頁面做成圓角也會報,前提是設計稿的直角看得見(沒有被圓角的外層裁掉,也不是跟後面同一個顏色)
- **內距 / 間距**:padding 四邊、auto-layout `itemSpacing` ↔ 實際子元素 gap
  - 網頁常把留白放在子元素裡面(`<li>` 有內距),或中間多一個裝飾用的元素。直接子元素的間距跟設計稿對不上時,改量設計子節點
    各自配到的元素之間的距離;子節點沒配到、子元素的數量或長度又不一樣,就不比。設計稿設成平均分配(space between)時也不比。
  - 設計稿的 padding 在頁面上常是子元素的 `margin` 撐出來的(容器 `padding: 0`、裡面的元素 `margin: 12px 20px`),畫面一樣。2.4 起那一邊算「padding ＋ 最靠近那一邊的子元素的 margin」——但只在加起來等於設計值、而且那段 margin 真的在容器裡時才算(區塊容器裡穿出去的 margin collapse 不會在裡面留白,照樣報)。對不上時報告照舊印 CSS 的 padding
- **相對位置**(`offsetX`/`offsetY`):自由擺放(非 auto-layout)容器的子元素,比「相對最近可靠兄弟/父層邊」的偏移——抓得到「尺寸顏色全對但擺錯位置」。參照只用可靠的邊(TEXT/HUG 的框不當參照、TEXT 不當目標、上方全是文字時 Y 誠實跳過),流動版面的行高漂移不會誤報。`compare.position: "none"` 可關閉
- **字體**:size 與 letter-spacing 依 `tolerances.fontSizePx`、line-height 依 `tolerances.sizePx` 做數值比對;weight 沒有容差,不一樣就算落差(相差不到 200 是 medium,200 以上是 serious)。font-family 是**軟落差**:會列在報告裡(嚴重度 `minor`、標成 soft),但不扣還原度分數,**也永遠不擋 gate**——`failOn` 含 `minor` 時也一樣,`--baseline` 模式也不把它算「新增」
- **顏色**:CIEDE2000 (ΔE) 設門檻,不是 hex 全等;解析含現代語法(`rgb(37 99 235 / .5)`、`color(srgb …)`、`oklch()`、`oklab()`、`lab()`、`lch()`、`color(display-p3 …)`、`color(xyz …)`、`color(srgb-linear …)`)。Chromium 的計算值保留原本的色彩空間,Tailwind v4 的半透明色與 `color-mix()` 會是 `oklab(… / 0.5)`。讀不懂的顏色(`color(rec2020 …)`、`color(a98-rgb …)`、`color(prophoto-rgb …)`)不比、不當成透明,`check` 會在 stderr 說跳過了幾個(2.5.0)

- **刻意不比絕對位置 x/y**:彈性版面下本來就會不同,比了 = 誤報 = 失去信任

下面這些跟 font-family 一樣都是**軟落差**:會列在報告裡,但不扣分、永遠不擋、`--baseline` 不算新增。刻意先做成軟的,等真實網站測出各自有多吵再說。

- **文字內容**(`text`):靠圖層名配上、文字卻不一樣的。忽略大小寫、空白、看不見的字元與引號樣式;元素有子元素時,設計稿的文字出現在裡面就算對。手動對應的圖層不比(設計系統常用佔位文字),快照基準不比(動態內容每次都不同)。`compare.text: "gate"` 會變成 serious 落差,快照基準也比;`"none"` 關掉。**兩邊的文字會寫進 `report.json` 與 Markdown 報告,每段最多 120 字元**,報告送到哪裡,這些文字就到哪裡
- **子元件順序**(`childOrder`):自動排版容器的子元件沿主軸的先後不同。用實際的框比,CSS 的 `order`、`row-reverse` 自然算對。會換行的容器比閱讀順序,在哪裡換行不一樣不算落差。絕對定位的子元件不比。有內距的容器也比,所以快照(記 padding、沒有自動排版資訊)和手寫的設計 JSON 也比得到
- **容器對齊**(`mainAxisOffset`、`crossAxisOffset`):子元件到自動排版父層邊的距離。只比距離應該固定的情況:兩邊尺寸都明確是 FIXED、不是文字節點、也沒有 padding 或尺寸落差能解釋這個位移。主軸只比第一個子元件,而且只在 `MIN`、`CENTER`、`MAX` 時比。順序與對齊都跟著 `compare.position`;target 的視窗寬度與設計稿不同時不比,版面可能合法重排
- **文字的相對關係**(`relation`,2.5.0):文字的位置不比 px(Figma 的文字框跟瀏覽器的不一樣),所以文字被移走以前看不出來。改比同一層、至少一個是文字的兩個兄弟誰在誰上面、誰在誰左邊:設計稿裡明確分開(隔 `PositionPx` 以上)、頁面上明確反過來才報;文字整個跑出容器也算。只在自由擺放的容器裡比(自動排版或有內距的容器已經比 `childOrder`),報在位移比較大的那一個,每個節點最多一條。只移動、關係都沒變的照樣抓不到;跟順序、對齊一樣跟著 `compare.position`
- **換行數**(`lineCount`):文字佔幾行,量實際的行框。副標換行、下面全被推開時,這就是根因。設計稿那邊用框高除以行高,固定高度的文字框不比
- **樣式**:`fontStyle`、`textDecoration`、`textTransform`、`textAlign`、`opacity`、`borderWidth`、`borderColor`、`shadow`、`shadowColor`、`gradient`。設計稿有寫才比:Figma 節點都有,手寫的設計 JSON 寫了什麼比什麼(`text.fontStyle`、`opacity`、`borderWidth`、`shadows`、`gradient` 等)。看不見的就不算:隱形的陰影、透明的邊框、跟底色同色的邊框,還有畫面上沒差別的大小寫轉換。透明度比元素自己的,不累積祖先。漸層比種類、方向與頭尾色,不比中間的色標;`to top right` 這種要看框的比例才知道的方向不比
- **外框**(`outlineWidth`、`outlineColor`,2.5.0):CSS 的 `outline` 不佔版面,以前完全沒比。先比粗細,一樣粗才比顏色。Figma 沒有獨立的外框:外側 stroke 可能被寫成 `border`、`outline` 或 `box-shadow`,所以 Figma 節點只在「方框沒有任何看得見的 stroke」時說「沒有外框」,有 stroke 的不比。快照照實記錄頁面上的外框;2.5.0 以前拍的快照沒量過外框,拿它們比時不比外框(快照信封的 `styleDefaultsVersion` 用來分辨)
- **圖片內容與顏色**(`image`、`imageColor`,預設關閉):`"compare": { "images": "soft" }` 會從整頁截圖裁出每個 `img`、`svg`、`picture` 與背景圖片,跟參考圖的同一個位置比。參考圖是 `parity snapshot` 基準旁邊的截圖、`designImage`,或從 Figma 匯出的 frame。分成兩項判斷(2.5.0;以前合成一個分數、共用 10% 門檻,顏色偏掉多半過不了):內容換了(明暗結構差超過 10%)報 `image`;內容沒換、顏色偏了(8×8 格的平均 CIEDE2000 超過 3——色相轉 10° 約 3.6,壓成 JPEG 品質 30 只有 0.5 左右)報 `imageColor`。純色圖只換了顏色算 `imageColor`。換壓縮格式或縮放不算落差。每頁要多拍一張截圖;Figma 來源另外會用掉 API 配額,每個 frame 匯出一次,存在 `.parity/cache`,`--refresh` 才重抓。沒有參考圖或匯出失敗時,只在 stderr 說一聲,check 照常

舊版拍的快照沒有這些樣式值,重新跑一次 `parity snapshot` 之前不會多出任何落差。

> 設計來源是 Figma 時,報告(`check --md` 寫出或 `parity report` 重生的 Markdown,以及本機 UI)裡的圖層名會**連回 Figma 的那個節點**——設計師點一下直接跳到圖層,不用自己翻。有設 `designFile` 時它優先於 `figmaFileKey`,snapshot/JSON 來源的報告不會有 Figma 連結。

> Markdown 報告把根本原因放前面(2.5.0;只改呈現,`report.json` 與 gate 不變)。好幾個元素同一個落差(一個 token 錯了)併成一列「3 elements: A, B, C」。一頁裡有可能的根本原因——文字整頁找不到的元件、尺寸／換行數／字級／內距的改變、被推出容器的文字——這一頁的位移就收進後面一組可摺疊的「連帶影響」,先列出那些原因。沒有這種原因的頁面,位移照舊留在主表:那可能就是真的移位。

## 給設計師的兩個方向

**新頁面守設計系統:`parity lint`**——只看設計稿這一邊,驗每個節點的值是否落在 `tokensFile` 的允許集合:顏色(ΔE 容差內命中即過)、fontSize / padding / itemSpacing / cornerRadius(等於任一尺寸 token 即過;間距/字級/圓角共用同一份 scale)。違規附「最近的 token」——訊息是「改成這個」,不是只有「你錯了」。有違規 exit 1,可進 CI。沒定義某維度的 token 就不 lint 該維度。離 token 只差一點的違規會標 `[near miss]`(跟下面 `--page` 同一個判準)。

**頁面本身也守設計系統:`parity lint --page`**——設計稿用對了 token,頁面照樣可能在旁邊手寫一個色碼。`--page` 開每個 target(視窗、`auth`、
`steps` 跟 `check` 一樣),拿頁面**實際用到的值**對 `tokensFile`——不需要配對,看每個看得見的元素:文字色、背景、邊框色、字級、內距、圓角。
同一個不在 token 裡的值只報一次,附用到的元素數與最多三個例子:

```text
target /: 12 elements, 1 near miss(es), 12 off-token value(s)
  ✘ near miss fontSize 30px on 1 element(s) — use font-size-2xl = 32px (off by 2)
      e.g. ‹body > h1:nth-of-type(1)›
  · off token background #F3F4F6 on 3 element(s) — nearest color-primary = #2563EB (ΔE 46.13)
      e.g. ‹#feature-card-1›, ‹#feature-card-2›, ‹#feature-card-3›
```

- **near miss**——離某個顏色 token ΔE 6 以內(`tolerances.colorDeltaE` 之外),或離某個尺寸 token 2px 以內且不超過值的四分之一:
  幾乎一定是手滑,所以**會擋**(exit 1),並說該用哪個 token。
- **off token**——附近沒有 token:故意的、第三方元件,或 token 檔少收的值。只列出、不擋——真實頁面這種值很多,一直紅的檢查會被關掉。
- token 色降透明度(分隔線用的 `rgba(<ink>, .14)`)算用了那個 token。
- token 檔是平面的「名稱 → 值」,所以尺寸 token 看名字分種類:`font`/`text`/`type` → 字級,`radius`/`rounded`/`corner` → 圓角,
  `space`/`spacing`/`gap`/`pad`/`margin`/`inset`/`gutter` → 內距;看不出種類的每一類都算。某一類一個 token 都沒有就不檢查那一類。
  (設計 lint 維持原本的做法,每個尺寸對全部的尺寸 token。)
- 拿這個專案自己的作品集網站、以它的 CSS 變數當 token 實測:三頁 616 個元素,兩個 near miss(同一個寫死的程式碼卡片標題列,
  `#2B271F`,在 `ink` 旁邊)與十二個 off token,全是直接寫在頁面 CSS 裡的顏色。

**照現況重畫/改版:`parity check --reverse`**——方向反過來:「期望」= 現況(實作)、「實際」= 你的設計稿。給設計師一張「我的稿跟現在線上差在哪」的清單;不做把關,永遠 exit 0。

## RWD 多斷點

同一個 URL、不同斷點,各對一個 Figma frame 即可——**渲染視窗 = frame 尺寸**,手機 frame 畫 375 寬,media query 自然生效:

```jsonc
"targets": [
  { "route": "/desktop", "frame": "10:2",  "url": "http://localhost:8080/" },
  { "route": "/mobile",  "frame": "10:99", "url": "http://localhost:8080/" }   // frame 是 375 寬的手機版
]
```

route 只是報告上的標籤,取好認的名字就行。frame 尺寸 ≠ 想測的視窗時,才需要在 target 加 `width` / `height` 覆蓋。兩個欄位各管各的軸:只給 `width` 時高度用預設的 800,只給 `height` 時寬度用 frame 的寬。

## Shadow DOM / iframe

擷取走**組合樹**:open shadow root、`<slot>` 塞進來的內容、同源 iframe(含 `srcdoc`)都看得到、都會比——web components 網站不再整塊隱形。shadow / iframe 內的元素 selector 以 `host >>> 內部路徑` 表示。

限制(誠實列):closed shadow root 與跨域 iframe 拿不到,跳過;map 檔的 selector 搆不到 shadow 內(`data-parity` 屬性不受限,照常可用)。

## 配對策略(以設計端為錨)

1. **自動文字錨定**:設計 TEXT 文字 ↔ 頁面文字(唯一才配;多個同文字時先用圖層名、再看它在哪一區:留下在「最近一個已配對祖先」那個元素裡面的,所以每張卡片的「了解更多」會對到自己那張。兩個設計節點只剩同一個元素可選時兩個都不配,不拿順序猜)
2. **圖層名 ↔ id / class / aria-label**(沒有 aria-label 時改看 `data-testid`):`CTA Button` 自動對上 `class="cta-button"`,行內 `<svg>` 圖示的 class 也算(2.5.0;以前讀不到 SVG 的 class)。唯一才配:同名而且大小合理的元素有好幾個時,先留下在「最近一個已配對祖先」那個元素裡面的,再留下包住最多已配對內容的;還剩不只一個,就列為 `ambiguous-name`,不拿第一個(2.5.0 以前拿文件順序的第一個)。反過來也一樣:同名的圖層比頁面上的元素多時,要有這種證據才配
3. **容器推論**:配不到的容器,用已配對的子孫反推(純結構,不猜):從它們的最近共同祖先往外,挑大小最接近設計框的那一層。碰到已經代表別的設計節點、或裡面有別的已配對節點的那層就停;一樣近時留裡面那層;沒有一層大小合理就不配(2.5.0;以前一律配最近共同祖先,常常是有內距的裡面那層)。只包一段字的框(設計稿把按鈕畫成框包字),配到字所在的元素或外面那層 wrapper,挑大小最接近框的(每一軸差 4px 或 10% 以內;兩層一樣近、或字的元素裡面只有一層而且那層也對得上時不配)。挑到字的元素本身時,兩個設計節點共用它(`auto-shared`):框比背景色、內距、圓角、尺寸,字比字體、顏色、內容(文字節點本來就不比尺寸與位置,這兩項不會重複報)(2.5.0)
4. **圖片與圖示**(`auto-picture`):照片和圖示沒有文字,圖層名又常常是 `image 13`,所以看它在哪一區:只看「最近一個已配對祖先」那個元素裡面的 `<img>`、`<svg>`、`<picture>`、`<video>`、`<canvas>`。大小對得上的(每一軸差 4px 或 10% 以內)只有一個,就配它;不然那個元素跟設計一樣大,而且設計與頁面這一區都只剩一張時也配,這樣圖片做錯大小會報出來,而不是列在未配對。不看順序,分不出來的就不配。Figma 的圖示是「框包向量」,由框代表整個圖示,裡面的向量照樣留在未配對清單。CSS 背景圖與圖示字型認不出來
5. **手動補漏**:HTML 加 `data-parity="圖層名"`,或 `parity.map.json` 寫 `{ "圖層名": "CSS selector" }`
6. 配不到 → **誠實列進未配對清單**(真正需要人補的才補)。文字節點的文字整頁都找不到時,原因是 `text-not-found`(元件不見),而不是「分不出來」——`gate.failOnUnmatched` 可以拿它擋 PR

## 設計稿沒有的元素(`compare.extras`)

配對以設計端為錨,所以預設情況下,設計稿根本沒有的元素——例如頁面頂端多一條 800×200 的橫幅——不會產生任何落差,
check 一聲不吭地通過。`"compare": { "extras": "list" }` 會在報告裡另外列出這類元素。**它只列出**:gate、exit code、
還原度分數、`summary` 計數與 `--baseline`,都跟沒開時一模一樣。要擋它們,用[嚴格模式](#嚴格模式gatestrict)。匿名統計會多送一個數字,也就是找到幾個這類元素,
不會送是哪些元素。預設是 `"none"`;`none` / `list` 以外的值
是設定錯誤(exit 2)——它是字串不是布林,`"false"` 這種手誤會直接報錯。

頁面元素同時符合下列條件才會列出:

- 沒被配對,也不是任何已配對元素的祖先(那些是版面容器);
- 不在已配對的設計**葉節點**裡面(一顆按鈕、一張圖裡面怎麼拆是實作細節),也不在「設計端子節點一個都沒配到」的已配對元素裡面
  (那些子節點已經在未配對清單裡,再列頁面那一邊等於同一個落差報兩次);
- 看得見:自己有文字、是 `img` 或 `svg`、或背景不是全透明;
- 落在搜尋範圍內的面積至少 **64×64 = 4,096 px²**。搜尋範圍是渲染視窗(預設就是設計 frame 的尺寸),往下延伸到設計稿最下面那個節點的底部——
  快照拍的是整頁,所以整頁都找;只畫一個螢幕的 Figma frame 就只找那個螢幕(設計稿沒畫到的地方沒有東西可對照)。門檻刻意取保守——圖示、細線、
  一個短字都在門檻下——第一版不開放設定。

巢狀的只列最外層符合條件的那一個。`ignore` 照常生效,`check --reverse` 一律不算。有東西時 `check` 會印出清單,
`--md` 與 `parity report` 會加一張表;本機報告 UI 與儀表板目前還不顯示(儀表板把它留在報告原文裡)。已知限制:擷取端沒有
記錄邊框、陰影、`opacity` 與裁切,所以**只靠邊框才看得見的元素不會被列出**,而被 `opacity: 0`、祖先的 `overflow: hidden`
或疊在上面的元素擋住的,可能被列出。

## 架構

一顆引擎(`Parity.Engine`,純函式庫)+ 多個外殼。引擎只比對「兩棵正規化的樹」:

```
IDesignSource ──→ DesignNode 樹 ──┐
  (Figma / JSON / 未來 XD、Sketch)  ├─→ Normalizer → Matcher → DiffEngine → FidelityReport
IImplementationSource → RenderedNode ┘
  (Playwright / 未來 WPF、桌面)
```

```
src/Parity.Engine/        引擎:唯一進入點 FidelityEngine
  DesignSources/          IDesignSource + Figma(REST + 本機快取)/ Json
  ImplementationSources/  IImplementationSource + Web(Playwright)
  Comparison/             Normalizer / Matcher / DiffEngine / ColorDelta(CIEDE2000)
src/Parity.Report/        報告契約:report.json 型別、ReportWire、還原度分數、baseline 比對
                          ——沒有任何套件相依,所以沒有 Playwright
src/Parity.Cli/           dotnet tool 外殼:parity check / init / install-browser、
                          本機報告 UI(parity serve)與 parity push(實驗性)
src/Parity.Storage/       baseline 歷史(EF Core + SQLite),parity baseline 背後的儲存層
src/Parity.Server/        團隊儀表板外殼(ASP.NET Core)——不上 NuGet
src/Parity.Server.Data/   它的資料庫(EF Core + SQLite,第一天就走 migrations)
web/                      儀表板前端(React + Vite + TypeScript);建置產物落
                          src/Parity.Server/wwwroot
tests/Parity.Tests/       單元測試(含 CIEDE2000 標準測資)
samples/demo/             離線示範:刻意做壞的頁面 + 設計 JSON
```

外殼有三家,而**引擎不知道它們任何一個存在**:

1. **CLI**(`Parity.Cli`)——在終端機或 CI 裡跑 `parity check`。三家裡只有這家有發成
   套件(NuGet / npm / GitHub Action)。
2. **本機報告 UI**(`parity serve`)——零建置的 SPA,只綁 127.0.0.1,給正在動手修落差的人看。
3. **團隊儀表板**(`Parity.Server` + `web/`)——讓報告累積下來的地方,有累積才有趨勢,
   也才讓「不碰工具的人」有地方可看。要自己部署,不上 NuGet,而且**還在開發中**
   (見下面 M7)。

> **儀表板的資料放哪。** web host 與管理指令(`create-project`、`create-invite`)用同一套規則找 SQLite 資料庫:
> 先看 `ConnectionStrings:parity`(`appsettings.json` 或環境變數 `ConnectionStrings__parity`),再看
> `PARITY_SERVER_DB`(檔案路徑),都沒有就是工作目錄下的 `parity-server.db`。這與 .NET 慣例「環境變數蓋設定檔」
> 相反:`appsettings.json` 裡的連線字串會勝過 `PARITY_SERVER_DB`——要從環境變數覆蓋它,請設
> `ConnectionStrings__parity`。理由:完整的連線字串是比較明確的設定,而且整合測試注入的連線字串不能被
> 開發機上的 `PARITY_SERVER_DB` 改道。

### 一台儀表板,兩種工具

同一台伺服器也收 **[XamlContrast](https://github.com/HSU-YU-MING/cornhsu-xamlcontrast)**(XAML App 的靜態 WCAG
對比度稽核)的報告:`xamlcontrast --push <report.json>` 把它 `--json` 寫出的檔案,經同一個 `POST /api/runs`
送上來,並帶 `X-Parity-Tool: xamlcontrast` 標頭(`parity push` 不送這個標頭,伺服器當成 `parity`)。同一個專案
可以同時有兩種工具的 run。XamlContrast 的 run 有自己的總覽卡(每個專案一張:低於 AA 的 fail · warn、覆蓋率)、
fail/warn 趨勢,與問題清單(檔案與行號、元素、XAML 裡寫的前景與底色、深淺兩個主題各自的比值、門檻)。
每一筆 XamlContrast 的 run 也看得到「跟同分支上一筆 XamlContrast run 比」的變化——新增、變差、修好、好轉的配對,
比法跟 XamlContrast 自己的 `--baseline` 一樣(一組配對 = 檔案、元素、前景、底色,不含行號;處數變多或最差比值變低就是變差)。
跟 `parity push` 一樣,XamlContrast 這一側在儀表板公開部署之前屬**實驗性**。

### 自己架

repo 根目錄有 `Dockerfile`。映像裡只有伺服器、它的資料層與報告型別,沒有別的:沒有瀏覽器、沒有引擎(CI 會檢查)。

```sh
docker build -t parity-server .
docker run -d --name parity -p 8080:8080 -v parity-data:/data \
  -e Parity__PublicUrl=https://parity.example.com \
  -e ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  parity-server
docker exec parity dotnet Parity.Server.dll create-project my-site          # CI token 只印這一次
docker exec parity dotnet Parity.Server.dll create-invite my-site you@example.com owner
```

| 設定 | 作用 |
|---|---|
| `Parity__PublicUrl` | 大家打開的網址。邀請連結用它組,不用伺服器看到的 `Host`(反向代理後面那可能是內部名稱)。必須是絕對的 `http(s)` 網址;寫錯時伺服器與管理指令都起不來。 |
| `Parity__KeysDirectory` | 簽登入 cookie 的金鑰放哪。映像裡預設 `/data/keys`。沒設的話,容器每重新部署一次,所有人都被登出。 |
| `PARITY_SERVER_DB` | SQLite 資料庫。映像裡預設 `/data/parity-server.db`。 |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` | 擺在反向代理後面時**一定要設**,而且只在你信任的代理後面設(否則任何人都能偽造來源 IP)。不設的話伺服器看到的是同一個 IP,一個人每分鐘試 20 次就能讓所有人登不進去。 |

- **資料全在 `/data`**:那裡掛 volume。TLS 交給前面的代理或平台。
- **只跑一個實例。** 資料庫是 SQLite,登入嘗試也只在單一行程內序列化;要跑多個實例得先換資料庫。
- **備份**:`docker exec parity dotnet Parity.Server.dll backup /data/backup-2026-10-26.db` 在伺服器照常運作時
  寫出一份一致的副本(SQLite 的 `VACUUM INTO`;不覆蓋既有檔案,資料庫不存在時也不會建一份空的)。記得複製到別台機器。
  還原:停掉伺服器、把副本放回資料庫的位置、再啟動。
- **監測**:`GET /healthz` 不需登入,資料庫有回應才回 `ok`,否則 `503`。

### 鐵則:雲端不跑瀏覽器

`Parity.Server` 唯一收掃描結果的入口是 `POST /api/runs`(其他寫入端點只管登入、邀請、成員、token 與刪除 run),它收的是**已經跑完的報告**。
不存在任何「給我一個 URL、我去掃」的端點,將來也不會有:**掃描永遠發生在你自己的機器
或你的 CI 上**——頁面、登入憑證、localhost 的埠本來就在那裡。

這不是實作細節,而是整個設計的安全主張。它使得儀表板**完全沒有 SSRF 攻擊面**:
沒有人交給它一個 URL 去抓。而且這條鐵則是靠結構、不是靠自律守住的——
伺服器的專案根本不引用引擎,只引用 `Parity.Report`(報告型別,沒有任何套件相依),
所以伺服器的建置產物裡既沒有 Playwright 組件、也沒有它的 driver。一條測試沿伺服器的
ProjectReference 走完整張圖,任何一個專案引用了 Playwright 或引擎就讓 CI 打紅;另一條在
伺服器端的程式引用了 Playwright 型別、或引擎的擷取端(`FidelityEngine`、`IImplementationSource`,
以及開 Chromium 的 `ImplementationSources.Web` 底下任何型別)時打紅。

## 本機報告 UI(M3)

```sh
parity serve --watch    # http://127.0.0.1:4321,檔案變更自動重掃(SSE 即時更新)
parity map              # 互動配對模式:點未配對圖層 → 點截圖上的元素 → 寫入 parity.map.json
```

好幾個圖層同名時,`parity map` 存的是節點 id(`"id:12:34": "#hero > img"`),手寫也可以這樣寫。AI agent 提的對應也在同一個畫面
等你接受或退回(見[給 AI agent 用](#給-ai-agent-用parity-mcp實驗性))。

- 落差清單(依嚴重度排序,精確數值 + 色票 + ΔE)
- 截圖疊框視圖:實線 = 實作框(顏色 = 嚴重度)、藍虛線 = 設計框、紅虛線 = 未配對
- **只綁 127.0.0.1**:報告含站點結構,不讓區網掃到
- UI 是零建置的靜態 SPA,dotnet tool 不需要 node 工具鏈

## 給 AI agent 用:`parity mcp`(實驗性)

`parity mcp` 在 stdin/stdout 上跑一個 [MCP](https://modelcontextprotocol.io/) server,讓改介面的 agent(Claude Code、Cursor、
VS Code……)自己拿設計稿驗收——跑的就是 `parity check`,用專案自己的 `parity.config.json`,不需要 agent 帶設計資料。

```sh
claude mcp add parity -- parity mcp                    # dotnet tool
claude mcp add parity -- npx -y cornhsu-parity mcp     # npm
```

其他用戶端在 MCP 設定裡填同一個指令(`"command": "parity", "args": ["mcp"]`)。在專案資料夾裡啟動,或加 `--config <path>`。

| 工具 | 做什麼 |
|---|---|
| `parity_list_targets` | 設定檔裡的頁面、設計來源、gate 條件、有沒有報告。不開瀏覽器。 |
| `parity_check` | 跑一次 check(可以只跑一個 `target`,或 `baseline: true` 走回歸模式)。回傳結論——`pass` / `fail` / `untrusted`,附 `parity check` 會給的 exit code——分數、最重要的落差(`limit`,預設 20 筆)與各自的建議 CSS 修法、未配對節點,以及告訴 agent 下一步做什麼的 `next`。會寫 `.parity/report.json`。 |
| `parity_get_report` | 不重跑,翻上一份報告:`route`、`prop`、`minSeverity`、`includeSoft`、`offset`、`limit`。 |
| `parity_match_context` | 一個頁面的設計圖層或頁面元素(`part`:`design` / `page`),寫成一棵樹,一行一個節點,附文字、框、已經配好的對應,以及哪些已經有提議在等。沒有東西要配的部分會收起來,行尾標 `(+12)`;`full` 列出全部。用 `offset`、`limit` 翻頁。 |
| `parity_suggest_matches` | 提議某個未配對的圖層對應哪個頁面元素,附信心與理由。框可以跟自己裡面的文字共用一個元素(按鈕與它的字)。存進 `.parity/suggestions.json`,**有人在 `parity map` 接受之前什麼都不會變**。 |

**讓 agent 補對應。** 跟它說「幫 /pricing 上 Parity 配不到的圖層提對應」,再跑 `parity map`:每一筆都看得到它指到哪裡,可以逐筆接受,
或一次接受全部高信心的。接受的會寫進 map 檔,之後的 check 只比數字,不需要 agent。小規模盲測(3 個頁面,設計檔由網頁反向產生)裡,
高信心的 244 筆對 233 筆,錯的都是差一層外框;信心較低的 130 筆只對 27 筆。一頁可能用掉幾萬個 token,設定頁面時做一次就好。

- 結果放在 `structuredContent`,同一份 JSON 也放一份在 text 區塊。參數錯、設定檔壞了、瀏覽器沒裝,回的是工具錯誤(`isError`)
  並附 `next` 提示,不是協定錯誤。
- 兩個 MCP 世代都接:2026-07-28 版(沒有握手、`server/discover`、版本放在 `_meta`),以及 2025-11-25 以前的 `initialize` 握手。
- 這裡跑的 check **不送匿名統計**:agent 每改一次就重跑一次,同一個專案會被重複計數。
- 圖層名、selector、期望值與實際值來自設計檔與頁面。server 的說明會請 agent 把它們當資料、不當指令;agent 也不該自己加
  `accept` 條目——結果裡會講明。
- **實驗性**:標記為穩定之前,工具名、參數與結果欄位可能在 2.x 的 minor 版變動。Parity 其他凍結的介面不受影響。

## 進 CI(M4)

Parity 的差異化就在「進 CI 把關」。這個 repo 本身就是一個 composite action:

```yaml
# .github/workflows/design-check.yml(你的專案)
name: Design fidelity
on: [pull_request]
jobs:
  parity:
    runs-on: ubuntu-latest
    permissions:
      contents: read
      pull-requests: write   # 讓 action 把還原度報告貼成 PR 留言
    steps:
      - uses: actions/checkout@v7
      # 起你的站(或改成部署到 preview URL,讓 config 的 url 指過去)
      - run: |
          npm ci && npm run build
          npm run preview &   # 例:serve 在 localhost:8080
      - uses: HSU-YU-MING/cornhsu-parity@v2   # @v2 跟隨最新 2.x
        with:
          config: parity.config.json
          figma-token: ${{ secrets.FIGMA_TOKEN }}   # 設計來源用本機 JSON 時可省略
```

行為:
- **PR 留言**:自動貼一則還原度報告(分數 + 落差表 + **建議修法**,最後一行是連到誤判/漏判回報表單的「Report a misjudgment」——只是連結,不會送出任何東西),同一則反覆更新不洗版——PM/reviewer 不用碰工具就看得到。
- **擋 PR**:落差超過 `gate.failOn`(或未配對節點的原因列在 `gate.failOnUnmatched` 裡)→ exit 1 → PR 打紅(**留言會先貼、再擋**)。
- **artifact**:`report.json` + Markdown 報告上傳供下載(artifact 名稱預設 `parity-report`,可用 `artifact-name` 改;根目錄就是 `report.json` 與 `parity-report.md`)。`report.json` 從設定檔旁邊的 `.parity/report.json`(`check` 寫出的位置)取,`config` 指向子目錄時也一樣。
- **同一次執行呼叫多次**:優先用 **matrix**(每個網站或設定檔一個 job),每次給不同的 `artifact-name`(例如 `parity-report-${{ matrix.site }}`)。每個名稱各自一個 artifact、各自一則 PR 留言;名稱相同的兩次呼叫,artifact 上傳會撞名。同一個 job 裡呼叫兩次,只在第一次通過時可行:第一次的 gate 失敗,job 就停在那一次的最後一步,第二次根本不會跑(沒有它的報告、留言或 artifact)。
- **匿名使用統計**:預設打開([送什麼、為什麼](#匿名使用統計));`share-stats: false` 關掉。job summary 會多一行,寫明送了、或為什麼沒送。

action 輸入:`config` / `target` / `working-directory` / `version` / `figma-token` / `baseline`(回歸模式) / `comment`(關掉 PR 留言) / `upload-report` / `artifact-name`(預設 `parity-report`;只收英數字與 `.` `_` `-`,最多 100 字,不可以 `-` 開頭、不可以全是點) / `share-stats`(預設 `true`;只收 `true` 或 `false`,其他值會讓 action 在安裝 Parity 之前就停下來)。

> action 透過 `dotnet tool install -g Cornhsu.Parity` 安裝(已發佈於 nuget.org):沒給 `version` 時裝最新的 2.x(`@v2` 不會跳到日後的 3.x),給了就裝那一版。**同一個 job 裡每次呼叫都裝到同一個全域位置,後面的呼叫不能裝比前面低的版本**(`dotnet tool` 拒絕降版)——例如第一次沒給 `version` 裝到最新的 2.x,第二次給 `version: 2.0.0` 就會失敗。同一個 job 裡的呼叫請給同一個 `version`,或改用 matrix。本 repo 的 `.github/workflows/ci.yml` 則是**直接從原始碼建置**並跑離線示範自我把關,不依賴發佈。
>
> **從 `@v1` 升級?** `v1` 停在 1.1.0,那一版的 action 在沒給 `version` 時會裝*任何* major 的最新版——沒固定版本的 `@v1` workflow 其實已經在跑 2.x。請改用 `@v2`,照 CHANGELOG 2.0.0 節的「升級必做」逐條處理;暫時想留在 1.x 就給 `version: 1.1.0`。

## 報告字彙表(給解析 `report.json` 的人)

- **未知的 key** — 消費端必須忽略不認得的 key。2.x 之內 `report.json` 只會**新增**欄位,既有的 key 不刪、不改名、不改型別(那是 3.0 的事)。下面的封閉集在 2.x 之內也不會多成員。
- `severity` — **封閉集**(拼寫與成員都凍結):`none` / `minor` / `medium` / `serious` / `critical`;`status`:`mismatch` / `missing`。
- `unmatched[].reason` — **開放集合**:解析端必須容忍未知值;已知值拼寫不變。目前:`no-anchor`、`ambiguous-or-missing-text`、`text-not-found`、`randomized-id`、`size-implausible`、`ambiguous-name`。
- `nodes[].matchedBy` — **開放集合**,同規則。目前:`selector`、`explicit`、`auto-text`、`auto-name`、`auto-container`、`auto-shared`、`auto-picture`。
- `extras`(每份報告,`compare.extras` 或 `gate.strict`)— 沒開時是 `null`(預設、`check --reverse`、以及這個欄位出現之前寫的所有報告);開了是 `{ "total": n, "items": [{ "selector", "tag", "box" }] }`,`total: 0` 加上空的 `items` 表示「開了、沒有」。`items` 依面積由大到小,每頁最多 20 筆(`gate.strict` 時 1,000 筆);`total` 是全部的數量。不帶元素文字。永遠不影響分數;只有 `gate.strict` 時會影響 gate。
- `nodes[].diffs[].accepted`(2.5.0)— 收下這條落差的 `accept` 條目寫的原因;有這個欄位的落差一定是 `"soft": true`。沒被收下的落差**不寫這個 key**,所以沒用 `accept` 的設定檔,報告一個位元組都不變。
- `fontsNotLoaded`(每份報告,2.5.0)— 頁面要用、卻沒載到的 web font,寫成 `"字型名 粗細 樣式"`(最多 20 個);都載到了是 `null`(這個欄位出現之前寫的報告也是)。擷取前先等 `document.fonts.ready` 最多 3 秒,之後還是 `loading`、或是 `error`(網址錯、被擋、CORS)的就列出;宣告了沒用到的字型不會下載,不列。有值時文字是用替代字型量的,`check` 與 Markdown 報告會明講:這一頁的文字落差可能全是這一個原因。永遠不影響 gate 與分數。
- `direction`(頂層,2.0.0 起)— **封閉集**:`forward`(一般的 `check`)/ `reverse`(`check --reverse`:期望與實際對調、不把關)。一律寫出;沒有這個欄位的檔讀成 `forward`。讀端只收小寫字串 `"forward"` 與 `"reverse"`——其他值(大小寫不同、數字、`null`)一律是錯誤,不猜。`parity report` 不對 reverse 報告做 gate,`parity push` 不推 reverse 報告。

## 回歸把關:baseline(M5)

已經有一堆落差的專案,不可能一開就「零落差才給過」。baseline 讓你**只擋新增/惡化**:

```sh
parity baseline save     # 把當前落差 + 還原度分數存成基準快照(SQLite,存 parity.baseline.db,自動標 git commit)
parity check --baseline  # 比對現況 vs 最新基準:只有「新增或惡化」才 GATE FAIL;並顯示分數走勢(基準 75 → 現在 83 ↑)
parity baseline list     # 看歷史快照(含分數欄 = 還原度走勢,給 PM 看方向)
```

> **CI 要用 `--baseline`,記得 `git add parity.baseline.db` 一起 commit**——它刻意放 repo 根(不放 `.parity/`,那裡通常被 gitignore),否則 CI 找不到基準會靜默退回一般 gate。路徑可用 config `baselineFile` 改。

- **新增**(基準沒有、現在有)或**惡化**(嚴重度變高)→ exit 1 擋 PR
- **修好**(基準有、現在沒了)會列出來鼓勵;**不變**的既有落差不擋
- 這個模式(已有基準時)不套用 `gate.failOnUnmatched`;未配對節點照常列出
- 適合漸進導入:先 `baseline save` 記錄現況,之後 CI 用 `check --baseline`,團隊只需「不要讓還原度更差」
- 要長期收下某一條落差、並寫下原因,改用 [`accept`](#收下單一條落差accept):收下的落差是軟的,`baseline save` 不存它,也永遠不算新增

儲存層是獨立的 `Parity.Storage`(EF Core + SQLite,`Pooling=False` 即時釋放檔案),引擎裡的 `BaselineComparer` 是純函式、可單元測試。

## 里程碑

- [x] **M1** 引擎 + CLI 雛形:設計端與實作端兩棵數值樹
- [x] **M2** 比對引擎:配對 + 數值 diff + 容差 + 未配對清單 + gate exit code
- [x] **M3** 本機報告 UI(`parity serve --watch`,Kestrel 綁 127.0.0.1)+ `parity map` 互動配對
- [x] **M4** GitHub Action:可重用 composite action(`action.yml`)+ 本 repo CI(build / test / 離線示範自我把關)
- [x] **M5** EF Core + SQLite baseline / 歷史(回歸把關 + 分數走勢)+ `ImageDesignSource`(圖片+標註+像素取樣)+ `parity snapshot`(凍結現況當基準)
- [ ] **M6**(選配)雲端外殼:公開網址掃描 + SSRF 防護——**明文不做**(2026-07-18 決定)。
  這跟 M7 *不是*同一件事:M7 什麼都不掃。當年否決的理由保留在 [ROADMAP.md](ROADMAP.md)。
- [ ] **M7** 團隊儀表板外殼(`Parity.Server` + `Parity.Server.Data` + `web/`)——**進行中,
  尚未發佈。** `parity push`(**實驗性**:伺服器尚未公開部署,指令與伺服器協定在 2.x 內可能隨 minor 版本改變,
  伺服器正式上線時再納入凍結)把跑完的 `report.json` 送到你自己架的伺服器;儀表板把落差
  用報告裡既有的量測座標畫成工程藍圖(零截圖上傳)、依專案與 route 給總覽與分數趨勢,
  並有帳號 / 專案角色 / 邀請連結。它也收 XamlContrast 的報告([一台儀表板,兩種工具](#一台儀表板兩種工具))。
  它自己的內部 M1–M4.6 已完成;內部 M5 的部署前置已完成(Docker 映像、對外網址、持久化的登入金鑰、線上備份),
  真正上線(主機、網域、TLS)還沒。**它只收報告,永遠不掃描**——見上面的鐵則。

> 未完成、已知盲點與下一步優先序見 [ROADMAP.md](ROADMAP.md);版本變更見 [CHANGELOG.md](CHANGELOG.md)。

## 匿名使用統計

2.1.0 起,`parity check` 每次執行會送一次**匿名使用統計**——**預設打開,CI 也是**。內容只有計數與分數區間,
用途是**學術研究**:真實專案的實作與設計稿差多少,只公開彙總後的結果。公開的資料說明頁(收什麼、做什麼用、保存多久)在
**<https://stats.cornhsu.com/>**。

**什麼時候送。** 只有 `parity check`,而且要跑出了報告(exit 0、1 或 3)。`--reverse`、`--stats-preview`、
其他指令、以 exit 2 結束的執行都不送。

**送出的全部欄位:**

| 欄位 | 意思 |
|---|---|
| `schema`、`tool` | 固定是 `1` 與 `"parity"` |
| `toolVersion` | Parity 的版本,例如 `2.1.0`(不含 commit hash) |
| `os` | `windows`、`linux`、`macos` 或 `other` |
| `ci` | `CI` 或 `GITHUB_ACTIONS` 是不是 `true` |
| `projectId` | `null`——除非你自己設了 `stats.projectId`(見下方) |
| `data.score` | `check` 印出的還原度分數(0–100) |
| `data.gateFailed` | `check` 的 exit code 是不是非 0(所以 `--baseline` 與 exit 3 照你 CI 看到的算) |
| `data.pages` | 報告涵蓋幾個 target |
| `data.designSource` | `figma`(API 或 `.fig` 檔)、`snapshot`(`parity snapshot` 寫出的檔)、`file`(其他設計 JSON)或 `image` |
| `data.designNodes`、`data.matched` | 設計節點數與配對到的節點數,所有頁加總 |
| `data.severity` | 各嚴重度的落差條數:`critical`、`serious`、`medium`、`minor` |
| `data.props` | 每個至少有一條落差的屬性:幾條落差、其中幾條是 `missing`、`abs(delta)` 落在各區間的條數——長度(`offsetX`/`offsetY`、尺寸、內距、`itemSpacing`、`cornerRadius`、`fontSize`、`lineHeight`、`letterSpacing`)以 px 分 <1、1–2、2–4、4–8、8–16、16–32、≥32;`color`/`background` 以 ΔE 分 <1、1–2、2–5、5–10、10–20、≥20;`fontWeight` 以字重分 <100、100–200、200–300、≥300。`borderWidth`、`shadow`、`mainAxisOffset`、`crossAxisOffset`、`outlineWidth` 與長度同區間;`borderColor`、`shadowColor`、`gradient`、`outlineColor`、`imageColor` 與顏色同區間;`opacity`、`image` 以 0–1 的差分 <0.05、0.05–0.1、0.1–0.25、0.25–0.5、≥0.5;`lineCount` 以行數差分 1、2、3–4、5 以上。`fontFamily`、`text`、`childOrder`、`fontStyle`、`textDecoration`、`textTransform`、`textAlign`、`relation` 沒有區間,只有條數,不送文字、圖層名稱或值 |
| `data.unmatchedBy` | 沒配對到的設計節點,依原因計數:`no-anchor`、`ambiguous-or-missing-text`、`text-not-found`、`randomized-id`、`size-implausible`、`ambiguous-name`,這一版沒列出的原因算 `other`。只列至少有一個節點的原因,全部都配對到是 `{}`。不送圖層名稱 |
| `data.extras` | `compare.extras`(或 `gate.strict`)找到幾個多餘的頁面元素,所有頁加總(截斷前的總數,不受每頁 20 筆的上限影響)。只有開了才有這個欄位。不送 selector、標籤名或框 |

**一律不送:** 網址、route、頁面或圖層名稱、selector、檔名或路徑、截圖、顏色值、設計稿內容、頁面或設計稿上的文字、圖片內容或圖片雜湊、token、repo 名稱或 ID、
使用者名稱、機器名稱。請求不帶 User-Agent、不帶 cookie。收集站不存 IP,也不存收到的時間(只記日期);
收集站架在 Cloudflare 上,Cloudflare 跟任何網路服務商一樣,在邊緣看得到連線位址。

**你不加,就沒有 ID。** 沒有 `stats.projectId` 時,任何一筆資料都連不到另一筆、也連不到你——也因此事後沒辦法挑出某一筆
刪除。想讓自己的多次執行算成同一個專案(也能要求刪除),就自己隨機取一個 ID,例如 `openssl rand -hex 12`,
或 PowerShell 的 `[guid]::NewGuid().ToString('N')`。Parity 不會從 repo、路徑或機器推算 ID;不是 16–64 個
`A–Z a–z 0–9 _ -` 字元的 ID 是設定檔錯誤(exit 2):

```jsonc
"stats": {
  "share": true,                                  // false = 不送
  "projectId": "REPLACE-with-your-own-random-id"  // 選配;不要抄別人的
}
```

**預覽。** `parity check --stats-preview` 照常執行、什麼都不送,在 stderr 印出這次會送的完整 JSON,最後一行是
會不會送、不送的原因。exit code、stdout 與報告檔都不變。

**怎麼關。** 任一種就夠;依下面的順序檢查,第一個說不送的就不送:

1. `DO_NOT_TRACK` 設成 `0`、`false` 以外的任何值——永遠優先。
2. `CORNHSU_SHARE_STATS`(與 [XamlContrast](https://github.com/HSU-YU-MING/cornhsu-xamlcontrast) 共用)或
   `PARITY_SHARE_STATS` 設成 `false`——其實 `1`、`true`、`yes`、`on` 以外的任何值都算,打錯字時往「不送」那邊錯。
3. `parity.config.json` 裡寫 `"stats": { "share": false }`。
4. GitHub Action 的 `share-stats: false`(它會設 `PARITY_SHARE_STATS=false`)。
5. 從原始碼建出來的版本與其他非發行版(版號以 `0.0.0-` 開頭,例如 `0.0.0-dev`)永遠不送。

跟設定檔裡其他的 key 一樣,拼錯的會被忽略:`"stats": { "shrae": false }` 什麼都沒關掉。開關有沒有生效,
用 `--stats-preview` 看。

**告知。** 在一台機器上第一次送的時候,`check` 會在 stderr 印一段簡短說明,並在使用者設定目錄
(Windows 是 `%APPDATA%`,其他是 `~/.config`)留一個標記檔 `cornhsu/parity-stats-notice`,之後就不再印——
刪掉那個檔就會再看到。CI 上每次送出都印一行。不送的時候什麼都不印,也永遠不寫 stdout。GitHub Action 另外在
job summary 寫一行:送了,或為什麼沒送。

**代價。** 連線最多等 1.5 秒、整體最多 3 秒,不重試,不跟隨轉址。送不出去的時候——離線、防火牆、收集站掛了——
什麼都不印,其他一切也不變:exit code、stdout、報告檔與 PR 留言都跟沒有統計時一模一樣。

## 安全

- **Parity 會連到哪裡**:Figma API(只在設計來源是 Figma 時)、你給 `parity push` 的儀表板、以及 `parity check`
  的[匿名使用統計](#匿名使用統計)送往的 `stats.cornhsu.com`(沒關掉時)。受測的頁面由本機的瀏覽器打開。除此之外不連任何地方。
- Figma token 走環境變數(`env:FIGMA_TOKEN`),不進 log、不進 URL(用 `X-Figma-Token` header)
- 抓過的 frame 存 `.parity/cache`(記得把 `.parity/` 加進 `.gitignore`),重跑不再打 Figma、可離線比對
- 本機報告 UI 只綁 127.0.0.1,另外還擋非預期的 `Host` header(DNS rebinding)與跨來源
  `POST`(CSRF)
- **團隊儀表板永遠不掃描任何東西**——它只收已完成的報告,所以沒有 SSRF 攻擊面。
  見[鐵則](#鐵則雲端不跑瀏覽器)

## 另見

[**設計還原度要怎麼自動檢查**](https://cornhsu.com/articles/figma-design-fidelity-check)
—— 講的是整個品類而不是這個工具:疊圖、像素回歸、屬性級比對三者回答的其實是不同的問題;
顏色為什麼不能用 hex 全等比、絕對座標為什麼不能比;以及這類工具幫不上忙的地方
(圖示 SVG 路徑、字型實際渲染、陰影、圖片裁切)。文中誠實列出同類工具,
並說明什麼情況下該選別人的方案。

[**XamlContrast**](https://github.com/HSU-YU-MING/cornhsu-xamlcontrast) —— 同作者的姊妹專案,
同一套哲學(數值檢查、CI 把關)。Parity 回答「**實作跟設計稿一不一樣**」(還原度);
XamlContrast 回答「**做出來的東西看不看得見**」(WCAG 對比,靜態掃 XAML 原始碼)。
一個守還原度、一個守可讀性;它的靜態顏色解析也是本專案未來
`WpfImplementationSource`(桌面 adapter)的預期值地基。

## License

MIT。NuGet 與 npm 套件另外夾帶第三方元件(Playwright、ImageSharp、SQLite 等;npm 套件還含 .NET runtime),
各自的授權列在 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)(英文),這份檔也隨 NuGet 套件與每個 npm 平台套件一起散布。
