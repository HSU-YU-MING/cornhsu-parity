# Changelog

版本規則:1.0.0 起依語意化版本與「演進條款」(見 1.0.0 節;2.0.0 節重申它適用於 2.x);0.x 期間為新功能升 minor、修正升 patch。

## 未發佈

**升級必做 (upgrade required):用 `--baseline` 的專案,升級後先跑一次 `parity check`,看結果再合併。** 重複的文字現在看它在哪一區,圖片與圖示也開始配對,
以前列在未配對的節點有些會配上並開始比屬性,真的不一樣就會報,基準裡沒有的會算成「新增」。`itemSpacing` 的量法也改了,以前的假落差會消失、
少數以前沒報的間距會開始報。設計稿是直角、頁面做成圓角,現在也會報。手動指定的框,裡面的文字現在也會配上並比對。設定檔沒動,六個凍結面只有加法。
*Projects using `--baseline`: run `parity check` once after upgrading. Repeated texts are now resolved by region, and pictures and icons are matched
too, so some nodes that used to be unmatched are compared for the first time; real differences on them show up as new. `itemSpacing` is measured differently too, and square corners that the page rounds are now reported. Text inside a frame you mapped by hand is now matched and compared too.*

- **新增:同一段文字頁面上有好幾個時,看它在哪一區**(配對規則演進,minor;`matchedBy` 仍是 `auto-text`,沒有新值)。
  三張卡片各有一個「了解更多」,以前只能靠圖層名分辨,分不出來就列 `ambiguous-or-missing-text`。現在卡片配好了,就留下在那張卡片裡面的那一個,
  跟 2.5.0 的同名消歧是同一個原則,只用結構,不看座標、不看順序。容器推論(第 4 關)與「框 + 文字」(第 3.5 關)配好的也算區域,
  文字配上之後又可能救回更多框與容器,所以反覆到沒有進展為止。
  - **還是不猜**:同一區裡有兩個一樣的字、兩個設計節點只剩同一個元素可選、或沒有任何已配對的祖先,都維持未配對。
    最後一種試過放寬成「整頁只剩一個就配」:條件 B 會多配對 43 個,但別的節點先配錯時剩下的就跟著錯(目錄的 History 配走標題,標題就配到目錄那一項),所以不收。
  - **實測**(論文評估語料:22 個非作者網站頁面,同一台機器、同一個 Chromium,master 與這一版各跑一次;master 的配對與 2.5.4 完全相同):
    圖層名照網頁 class 命名的條件 A,基準頁配對正確 5,442 → 5,859(74.9% → 80.7%),配錯 11 → 12;模擬 Figma 命名的條件 B,
    4,302 → 5,134(53.2% → 63.5%),配錯 52 → 54。多出來的配錯全是容器推論多配的,不是文字。基準頁的假硬落差 A 維持 0,B 128 → 130,CI 會紅的頁面數不變。
    六種良性變化下,會紅的頁面數兩個條件都沒有增加。
  - 植入錯誤(兩個條件共 3,176 例)直接回報多 122 例、少 0 例,107 個順序對調案例也沒有變少;「會擋」多 61 例、少 2 例(都是元件不見的案例,
    兩例都仍列在未配對)。語料的設計檔是從網頁反向產生的,結構本來就一致,分數變好不等於真實 Figma 變準。
  *When several elements share a text, Parity now keeps the one inside the element its nearest matched ancestor got (each card's "Learn more"
  finds its own card). It still refuses to guess: two identical texts in one region, two design nodes left with the same element, or no matched ancestor stay unmatched.*

- **新增:圖片與圖示的配對**(`nodes[].matchedBy` 多一個值 `auto-picture`,開放集合的加法;minor)。
  照片和圖示沒有文字,圖層名又常是 `image 13`,以前多半列 `no-anchor`,圖片做錯大小完全看不到。現在看它在哪一區:最近一個已配對祖先裡面,
  大小對得上的圖片只有一張就配;不然區域一樣大,而且設計與頁面這一區都只剩一張時也配,做錯大小才報得出來。不看順序,分不出來的照樣不配。
  - **Figma 的圖示是「框包向量」,由框代表**:真實的按鈕是 `Icon` 16×16 → `Add` 16×16 → `Vector` 8×8,頁面上只有一個 16×16 的 `<svg>`。
    裡面的向量從來不拿去配(會報假的尺寸落差),照樣留在未配對清單。有底色、邊框或留白的框是放圖示的按鈕,往裡面找;一排圖示各算各的;
    幾層一樣大時選尺寸固定的那層(隨內容縮放的尺寸不比)。
  - 沒有框包著的純色矩形或向量說不準是什麼,不配,但會讓「只剩一張」不成立。圖片的圓角由外面一樣大的框裁切時,配那個框。CSS 背景圖與圖示字型認不出來。
  - `DesignNode` 多選填的 `hasImageFill`(有沒有圖片填色),Figma 與 `.fig` 會填;快照不寫,既有快照逐位元相同。
  - **實測**(同一份語料,跟只有上一條的 master 比):基準頁配對正確條件 A 5,859 → 6,114(80.7% → 84.2%)、條件 B 5,134 → 5,389(63.5% → 66.6%),
    配錯維持 12 與 54。假硬落差 A 維持 0,B 130 → 133,多的 3 條是跟著配上的容器報間距,會紅的頁面數不變。
    良性變化下只有條件 B 的「換字型」多紅一頁(17 → 18):兩個放圖示的按鈕現在配上了,字變寬,按鈕也跟著變寬。
  - 植入錯誤(3,176 例)直接回報多 85 例、少 0 例,「會擋」多 40 例、少 0 例。改尺寸的直接回報 A 22 → 49、B 0 → 24(各 102 例)。
    這些頁面上的圖片配對約 3.7 萬次,錯 2 次。語料的設計檔是從網頁反向產生的,一張圖就是一個圖層,沒有框包向量的結構。
  - **真實設計稿上幫助很小**:Ant Design 的 Figma 設計檔 57 個整頁畫面對它的 4.x 官網,29,036 個設計節點裡配上的 1,692 → 1,704,
    新配的圖片 9 張(6 對 3 錯,錯的三張都是外層先被圖層名規則配錯),硬落差 1,229 → 1,234,紅燈頁數不變。設計稿裡的圖片與圖示約 4,300 個,
    多數沒配上:同一區裡有好幾個一樣大的,或外層還沒配好。**語料的進步幅度不能當成真實設計稿的進步幅度。**
  *Photos and icons now match without text or a telling layer name: inside the element the nearest matched ancestor got, Parity takes the only picture
  whose size fits, or, in a region of the same size, the last one left on both sides, so a wrongly sized picture is reported. A Figma icon is a frame around vectors; the frame stands
  for it and the vectors inside are never compared. Order is never used, and look-alikes stay unmatched.
  On real designs the gain is small so far: 57 full-page frames of the Ant Design Figma file against its 4.x site gained 9 picture matches (6 correct).*

- **修正:設計稿有好幾份同樣的文字、頁面上的元素比較少時,不再先到先得**。以前頁面只剩一個就配給圖層順序在前面的那一份,
  等於拿順序猜。現在還沒配的份數比剩下的元素多時,先看它在哪一區,看不出來就列 `ambiguous-or-missing-text`。
  - **實測**:上面那 57 個真實設計稿畫面,用示範區塊判斷得了對錯的字,落在正確區塊的 510 → 531,落在錯誤區塊的 38 → 22;硬落差 1,236 → 1,162(網頁重新載入過,起點跟上一條差 2)。
    評估語料基準頁的配對、假落差與紅燈頁數都不變;植入錯誤(3,176 例)直接回報多 25 例、少 0 例。
  - **會擋的少了 23 例**:都是文字被改掉或元件不見。以前那段字會配到別的地方同樣的字,報出一串不存在的字級、顏色落差,CI 因此變紅,理由是錯的;
    現在有 21 例列成未配對或「文字不同」,這兩種預設不擋。另外 2 例(全部案例裡共 3 例)原本就分不出來,現在什麼都不多報。
    要讓元件不見也擋,用 `gate.failOnUnmatched`。
  *When the design repeats a text more often than the page has elements for it, the first layer no longer takes the element. It is resolved by region or listed as unmatched.
  23 of 3,176 seeded faults no longer turn CI red: the red came from invented differences on an unrelated element with the same text. Use `gate.failOnUnmatched` to block on missing elements.*

- **修正:設計稿有好幾個同名的圖層、頁面上對得上的元素比較少時,也不再先到先得**。跟上一條同一個問題,發生在圖層名那一關。
  現在要有證據(在同一個已配對的區域,或裡面的內容已經配在那個元素裡)才配,看不出來就列 `ambiguous-name`。同名的一層包一層(Button 裡面還有 Button)算同一個,照舊配外層。
  - **實測**:同樣那 57 個真實設計稿畫面,落在錯誤區塊的配對 54 → 39,落在正確區塊的 668 → 655,硬落差 1,162 → 1,035;上面那 3 張配錯的圖片都不再配錯。
    少掉的正確配對多半是以前碰巧拿對的,例如設計稿有好幾個同名圖示、頁面只有一個。
    評估語料條件 A 完全不變;條件 B 配對正確 5,389 → 5,409、配錯 54 → 46、假硬落差 133 → 122、基準頁紅燈 14 → 13。植入錯誤(3,176 例)直接回報多 3 例、少 0 例。
  *The same first-come-first-served problem is fixed for layer names: when several layers share a name and the page has fewer matching elements,
  Parity needs evidence (the same matched region, or matched content inside) before pairing, otherwise the layers are listed as `ambiguous-name`.*

- **修正:手動把框指到一個元素,框裡的文字就被擠成未配對**(配對規則演進,minor)。複製按鈕在設計稿是一個框(圖示加文字),頁面上只有一個 `<button>`:
  用 map 檔或 `data-parity` 把框指過去,元素就被框拿走,文字沒有元素可配。現在元素寫的就是框裡那段字時,兩個共用它;框裡有兩段一樣的字就不猜。
  *Mapping a frame by hand no longer pushes out the text inside it: both share the element when it holds that text.*

- **新增:嚴格模式 `gate.strict`**(設定檔的加法,預設 `false`;minor)。打開後三種錯誤都擋:文字寫錯、設計稿的文字整頁找不到、頁面多出設計稿沒有的元素。
  前兩種以前要分開設 `compare.text` 與 `gate.failOnUnmatched`,第三種以前只能列出、不能擋。
  - **`--baseline` 時只擋新出現的**:文字不見與多出來的元素存進基準(借用原本的落差表,schema 沒動),基準裡有的不擋。插進一個元素讓後面的
    `nth-of-type` 全部往後移時,靠標籤與大小認出原本那些。已經有基準的專案開 strict 要重存一次,看起來像這種情況時 `check` 會提醒。
  - 開著時 `report.json` 的 `extras.items` 每頁上限從 20 筆放寬到 1,000 筆,拿來跟基準比;Markdown 報告與主控台照舊只列 20 筆。
  - `parity init` 的範本多一行 `"strict": false` 與說明。既有的設定檔不受影響。
  - **實測**(論文評估語料 22 頁,植入錯誤 1,588 例,先存基準再比):會擋的從 617 → 859 例(圖層名照網頁 class 命名),433 → 678 例(模擬 Figma 命名)。
    多出元素 0 → 110/110,改文字 0 → 92 與 77/108。同一頁沒改時不會擋。加一層不影響排版的 wrapper,22 頁裡有 1 頁會誤擋(外層元素消失,裡面的被當成新的)。
  *New `gate.strict` (off by default): fails on wrong text, missing text and elements the design does not have. With `--baseline`, only new ones fail.*

- **修正:設計稿是直角、頁面做成圓角,以前不會報**(量測語意改變,minor;Figma 與 `.fig` 來源)。Figma 在直角時會省略 `cornerRadius`,以前當成「不知道」就不比。
  現在直角看得見才當成 0:自己有填色或邊框、沒有貼著圓角祖先的角、跟後面不同色、同一層沒有遮罩。植入的 91 個圓角錯誤,會擋的從 30 → 54 與 20 → 32 個
  (語料的設計檔照同一套規則補上 0),基準頁沒有多出落差;Ant Design 的設計稿 57 頁只多 1 條,是真的不一樣。
  *Square corners in Figma are now treated as radius 0 when they are visible, so a page that rounds them is reported.*

- **修正:外框配對正確、畫面也一樣,間距卻報錯**(`itemSpacing` 的量測語意改變,minor)。以前拿設計稿的間距去比頁面元素**直接子元素**之間的距離。
  網頁常把留白放在子元素裡面(`<li>` 有內距、設計稿是文字直接排),或中間多一個裝飾用的元素,就會報一條多半是 critical 的假落差。
  現在直接子元素的間距對不上時,改量設計稿相鄰的兩個子節點**各自配到的元素**之間的距離;沒有配對可用,而且子元素的數量或長度跟設計稿不一樣,就不比。
  絕對定位的裝飾不算在間距裡,設計稿設成平均分配(`SPACE_BETWEEN`)時不比(那時 `itemSpacing` 在 Figma 裡沒有作用)。
  - **實測**(論文評估語料,22 個非作者網頁,條件 B):基準頁的假硬落差 122 → 59 條,其中間距 65 → 2 條;CI 會誤亮紅燈的頁面 13 → 2 個。條件 A 不變。
    Ant Design 的設計稿 57 頁,間距的硬落差 14 → 1 條。
  - **沒有換來漏抓**:植入錯誤 3,176 例,直接回報都是 1,520 例,一例都沒有少;「會擋」多 9 例、少 7 例,少的都還列在報告裡,
    以前會擋是元件不見、換字型、改內距時連帶出現的間距落差。語料沒有「把間距改壞」這種案例,所以另外把 301 個配對正確的容器逐一拉大間距 8px:
    原本沒事、改壞才報的,237 → 286 個;剩下 15 個不再比。
  *Fixed false `itemSpacing` gaps: when the children's own gap does not match the design, Parity now measures between the elements the design's children
  matched, and skips the comparison when there is nothing comparable. On the evaluation corpus, pages that would wrongly fail CI dropped from 13 to 2.*

- **新增(實驗性):讓 AI agent 提對應、由人確認**。規則配不到的圖層(好幾個同名的 `Frame 12`、整排一樣的圖示),agent 看得懂內容就認得出來。
  `parity mcp` 多兩個工具:`parity_match_context` 給設計與頁面兩棵樹(文字、大小、已經配好的),`parity_suggest_matches` 收 agent 提的對應。
  提議存在 `.parity/suggestions.json`,**在人接受之前不影響任何結果**;打開 `parity map` 會列出來,點一筆看它指到哪裡,逐筆或整批接受高信心的,
  接受了才寫進 map 檔,之後的 check 照舊只比數字、不需要 agent。agent 只回元素編號,selector 由 Parity 自己的擷取查出來。
  - **map 檔的鍵可以用節點 id**(加法):`"id:12:34": "#hero > img"`。設計稿有好幾個同名圖層時,用名字指不出是哪一個;
    `parity map` 遇到同名的圖層也自動改存 id(以前會配到順序在前面的那一個)。別的畫面的 id 條目不會互相干擾。
  - **實測**(盲測,agent 看不到答案):3 個非作者網頁(設計檔由網頁反向產生、圖層名換成 Figma 預設命名)上,只收高信心的提議,配對正確 55.6% → 85.6%,
    配錯 3 → 21 個。高信心的 244 個對 233 個,錯的全是差一層外框;中低信心的 130 個只對 27 個,所以整批接受只有高信心的。
    樣本很小,而且不是人畫的設計稿。一頁大約用掉 7～15 萬個 token,適合設定時做一次。
  - **從頭到尾走一遍**(全新的 agent 只靠 MCP 工具,提完在確認畫面接受,再重跑 check;2 個沒測過的網頁,同一份語料):
    Node.js 首頁配對正確 132 → 188(共 188 個),BBC 手機版只收高信心的 256 → 332(共 337 個)。134 筆提議全對,沒有多出落差。
    這兩頁設計圖層的框跟網頁完全一樣,真實設計稿不會這麼好認。用自己寫的用戶端走 stdio,沒有在現成的 agent 軟體裡試過。
  - 框與框裡的文字可以提同一個元素;頁面那棵樹標出元素已經配給哪個圖層;等人確認的提議在設計樹標成 `proposed=E12`,
    換一個 agent 來不用重做;請人確認的指令帶完整的設定檔路徑。
  - **兩棵樹預設只列還沒配到的部分**:裡面全配好的圖層、不可能是答案的頁面元素收起來,行尾標 `(+12)`;`full: true` 列出全部。
    評估語料 22 頁(模擬 Figma 命名)合計少 47%,2,616 個可以提的正確元素全部還看得到。BBC 手機版再跑一次,AI 用掉的 token 約 15 萬 → 13 萬
    (前一次它自己跳過了大半棵頁面樹),提議仍然全對;沒測過的 Hacker News 只收高信心的,配對正確 262 → 353(共 356 個),93 筆提議全對。
  - 接受之後配上的節點變多,會比到以前沒比的東西,可能出現新的落差。
  *New and experimental: an AI agent can propose matches over `parity mcp` (`parity_match_context`, `parity_suggest_matches`). Proposals wait in
  `.parity/suggestions.json` and change nothing until a person accepts them in `parity map`; only then are they written to the map file.
  Map file keys may now be node ids (`"id:12:34"`), which `parity map` uses when several layers share a name.*

- **儀表板前端的相依**(不影響出貨的套件:`web/` 建到 `Parity.Server`,NuGet／npm 的工具不帶它):react、react-dom 19.2.8 → 19.3.1,
  @types/react 19.3.4、@types/react-dom 19.3.0(合併 dependabot #126)。`web/` 建置通過,`npm audit` 0。

## 2.7.0 — 2026-12-22

**Playwright 換成 1.66.1(Chromium 161),升級後要重跑一次 `parity install-browser`。量出來的東西沒有變**:
拿 2.5.4(Chromium 156)與這一版跑同一批頁面(作品集 32 個 target、離線示範的乾淨複本),`report.json` 除了路徑逐欄相同。
這次 Playwright 只升 patch,但 Chromium 跟著換了 major,所以照演進條款發 minor。其餘是建置與測試用的相依,不影響出貨的東西。

**升級必做 (upgrade required):升級後重跑一次 `parity install-browser`。** Microsoft.Playwright 從 1.66.0 升到 1.66.1,Chromium 換成
revision 1260(Chromium 161.0.8219.4,原本是 1259／160)。不重跑的話,`check` 等要開瀏覽器的指令會 exit 2(`Chromium is not installed yet`)。
GitHub Action 每次都會自己裝,不用做。npm 通路需要的 Node 版本沒變(仍是 20 以上)。
*After upgrading, run `parity install-browser` once: Chromium moved to revision 1260. The GitHub Action does this for you.*

- **相依:合併 dependabot #123**:Microsoft.Playwright 1.66.0 → 1.66.1。NuGet 套件裡帶的 Node.js 從 26.15.0 換成 **26.15.1**
  (只在 NuGet 通路;npm 平台包本來就拿掉 Node)。Node 自己的 LICENSE 只差兩行(Unicode 的 copyright 年份、內附 zlib 的版本行),
  授權種類沒變,THIRD-PARTY-NOTICES 指向套件裡那一份,所以只改版本。driver 的 NOTICE、LICENSE、ThirdPartyNotices 兩版逐位元組相同。
  ⚠ 比對的舊版是 2.5.4 而不是 2.6.0:這台機器上沒有 2.6.0 要的 Chromium 1259,而 2.5.4 → 這一版跨了兩次 Chromium 換版(156 → 161),比只跨一次更嚴。

- **儀表板前端的建置相依**(不影響出貨的套件):vite 6.4.5 → 6.4.6(GHSA-p4f5-76q4-ffq7:dev server 開放到網路上時可被遠端執行程式;
  這裡的設定沒開 `server.host`,只聽本機)、semver 6.3.1 → 6.3.2(`npm audit` 一起抓到的)。
  套件裡的 wwwroot 是編好的靜態檔,不含 vite。`.github/dependabot.yml` 補上 `web/` 的 npm,以後這類升級會自己開 PR。
- **測試相依**(不影響出貨的套件):xunit.runner.visualstudio 4.0.1 → 4.0.2(合併 dependabot #124)。
  `web/` 的 dependabot 不自動提 major(#122 把 vite 8、TypeScript 7 跟小版本綁在一起,建置紅了)。

## 2.6.0 — 2026-12-18

**Playwright 換成 1.66(Chromium 160),升級後要重跑一次 `parity install-browser`。量出來的東西沒有變**:
拿 2.5.4 與這一版跑同一批頁面(作品集 32 個 target、離線示範的乾淨複本),`report.json` 除了路徑逐欄相同。
其餘是相依升級(ImageSharp 3.2.1、EF Core 10.0.16、ZstdSharp 0.9.1)、儀表板一處說法、套件標籤與發版流程。

**升級必做 (upgrade required):升級後重跑一次 `parity install-browser`。** Microsoft.Playwright 從 1.64 升到 1.66,Chromium 換成
revision 1259(Chromium 160,原本是 1248／156)。不重跑的話,`check` 等要開瀏覽器的指令會 exit 2(`Chromium is not installed yet`)。
GitHub Action 每次都會自己裝,不用做。npm 通路需要的 Node 版本沒變(仍是 20 以上,Playwright 自己的 `engines` 也是 `>=20`)。
*After upgrading, run `parity install-browser` once: Chromium moved to revision 1259. The GitHub Action does this for you.*

- **相依:合併 dependabot #109、#111、#113、#116**(#110 被 #116 取代,不另外合)。
  - Microsoft.Playwright 1.64.1 → 1.66.0:NuGet 套件裡帶的 Node.js 從 24.22.1 換成 **26.15.0**(只在 NuGet 通路;npm 平台包本來就拿掉 Node)。
    Node 自己的 LICENSE 少了一個內附元件(`large_pages`),THIRD-PARTY-NOTICES 指向套件裡那一份,所以只改版本。driver 的 NOTICE、LICENSE、
    ThirdPartyNotices 兩版逐位元組相同。
  - ZstdSharp.Port 0.8.8 → 0.9.1:授權與 copyright 行查過沒變(MIT,2021 Oleg Stepanischev)。
  - EF Core 一系 10.0.14 → 10.0.16(Parity.Cli 解析到的 `Microsoft.EntityFrameworkCore*`、`Microsoft.Data.Sqlite.Core`、
    `Microsoft.Extensions.DependencyModel` 都跟著到 10.0.16;SQLitePCLRaw 仍是 3.0.5)。
  - 只在建置或測試用的:SourceLink 11.0.101(`ExcludeAssets="runtime"` 照舊,`System.IO.Hashing` 不進套件)、
    Microsoft.NET.Test.Sdk 18.13.0、Microsoft.AspNetCore.Mvc.Testing 10.0.16、coverlet.collector 10.1.1;CI 的 actions/setup-dotnet 6.1.0。
  - THIRD-PARTY-NOTICES 的版本表跟著改(七格)。

- **相依:SixLabors.ImageSharp 3.2.0 → 3.2.1**(none)。解出來的像素沒有變,而這是實測的不是推論:
  `ImageDesignSourceTests` 裡守像素與 profile 的那兩條(`Skipping_metadata_leaves_the_decoded_pixels_unchanged`、
  `Decoded_design_images_carry_no_icc_or_exif_profile`)真的跑過並通過,全套 1808 條通過、0 失敗。
  THIRD-PARTY-NOTICES 的版本跟著改;授權全文兩版**逐位元組相同**(LICENSE 的 sha256 一致),所以那一節的說明不動。
- **測試:`exif.jpg` 的 fixture 改成先設好 tag 再指派 profile**(none)。`WriteMetadataFixture` 原本先把**空的**
  `new ExifProfile()` 指派給 `img.Metadata.ExifProfile`、再對它設 tag;ImageSharp 3.2.1 起 `set_ExifProfile`
  會驗證輸入,空的直接丟 `ArgumentException: The EXIF profile is invalid or empty.`。寫出去的位元組不變。
  ⚠ **不是「只有兩條紅所以是小事」**:掛掉的正是守像素與 profile 的那兩條,而且掛在 fixture 建構階段 ——
  它們一個斷言都還沒跑到。所以在修好之前,「3.2.1 會不會改變解出來的像素」是**完全沒被驗證過**的,
  紅燈遮住的正是那個答案。

- **套件中繼資料:搜尋標籤補上「設計還原度」這一類的說法**(none)。NuGet 的 `PackageTags` 加 `design-fidelity`、`property-level-design-qa`、`figma-to-code`,npm 的 `keywords` 加 `design-fidelity`、`figma-to-code`。原有的標籤一個都沒拿掉。只影響套件頁面與搜尋,下一次發版才會出現在 nuget.org／npm。

- **儀表板:XamlContrast 換了鍵的寫法時,「跟上次比」會明講那一排不是真的變化**(none)。
  XamlContrast 1.6.0 把 baseline 鍵的 `element` 改成帶隱含樣式的鏈路徑、`bg` 改成模板裡真正
  畫底的那一層(它的 `Baseline.KeyVersion` 1 → 2)。伺服器這邊照它的寫法手刻了一份同樣的鍵
  (`ContrastCompare`),鍵的**欄位**沒變,所以比法一個字都不必動 —— 但同一組配對在新舊兩筆 run 裡
  身分不同,於是跨版本的比對會冒出一整排「新增」與「修好」,而那些都不是使用者的程式碼變差了。
  XamlContrast 自己的 `--baseline` 遇到這種情況是拒讀舊檔並叫人重寫;伺服器沒有那個選項
  (兩筆 run 都已經收了),所以至少要說得出「這兩筆的鍵不是同一種」。
  `ContrastCompare.KeyVersionOf` 照 `toolVersion` 推鍵的版本(1.6.0 起 = 2、之前 = 1),
  `/api/runs/{id}/changes` 多回 `keyVersion` 與 `prevKeyVersion`,畫面在兩邊不同時換成更重的那一句。
  **推不出來的一律 null,不猜** —— 空的、讀不懂的,以及 `0.0.0-*`(原始碼建置,可能是任何一版的程式碼)。
  原本只有「兩筆的工具版本不同」那一句,它每個 patch 都會出現,等於沒有人會當它一回事。
  ⚠ XamlContrast 下一次遞增 `KeyVersion` 時,`KeyVersionOf` 要加那一版的邊界(測試會提醒)。

- **發版流程**(none):GitHub Release 的內容改成在**推上 nuget.org 之前**就抽好,
  抽不到就直接擋下。原本抽取放在最後一步「Create GitHub Release」,抽不到會安靜退回
  一句 `See CHANGELOG.md.` —— 而那一步跑到的時候套件已經不可逆地發出去了,在那裡失敗
  救不回任何東西。現在抽取搬進最前面那個「CHANGELOG 頂端必須等於 tag」的守門:
  唯一真的會中的情況(標題寫了但底下沒有內容)會在什麼都還沒發出去的時候被擋住,
  此時刪 tag 重來還救得回來。抽出來的內容存進 `$RUNNER_TEMP`,發的時候用 `--notes-file`
  讀,全程只抽一次,兩邊不會漂開。

## 2.5.4 — 2026-11-13

**只動發版流程與 CI。工具本身一個字都沒改,報告與 finding 完全相同。**
兩項都是把姊妹專案 PolyMigrate 已經在做、而這邊漏掉的做法補回來。

- **發版流程:npm 發佈前先擋 npm token**(none)。`release.yml` 新增一個排在所有發佈動作之前的守門:
  環境變數或 `.npmrc` 裡出現 npm 認證設定就直接失敗。兩件事讓它有必要,都是 PolyMigrate 2.1.0 實際踩到的:
  `NPM_TOKEN` 這類 secret 平常是休眠的,但只要有人加了同名的,npm 就會**安靜地繞過信任發布**、
  回到長效金鑰;而 token 認證與 provenance 互斥——workflow 有 `id-token: write` 時 npm 會自動嘗試簽
  provenance,認證若走 token,憑證申請就 403(`CA_CREATE_SIGNING_CERTIFICATE_ERROR`)。
  守門排在三個階段之前,失敗時一包都還沒出去。

- **發版流程:一個平台包發失敗,不再擋住排在它後面的**(none)。
  `scripts/publish-npm-packages.sh` 的 `platform` 階段原本靠 `set -e`,第一包失敗就整個中止,
  於是一次失敗要重跑很多趟才推得完(PolyMigrate 2.1.0 的教訓)。現在後面的照樣試,
  **但整個階段仍然失敗**——入口套件絕不會在平台包不齊的情況下發出去,錯誤訊息會指名是哪幾包。
  為此 `set -euo pipefail` 改成 `set -uo pipefail`,每個失敗點改為明寫;
  順帶補上「`version` 讀不出來就停」(拿掉 `-e` 之後它會帶著空字串往下跑)。

## 2.5.3 — 2026-11-13

**設定檔打錯字不再靜默吞掉。** 對外契約、CLI 與 exit code 不變;**不是**硬錯誤,見下面的取捨。

- **設定檔裡不認得的屬性會被列出來警告**(影響所有版本)。`System.Text.Json` 預設把不認得的
  欄位丟掉,所以 `{"tolerances": {"sizePx": 4}}` 打成 `{"tolerances": {"sizePix": 4}}` 時
  **載入完全沒有任何訊息**,公差其實還是預設的 2 —— 使用者以為自己放寬了標準而其實沒有,
  然後對著紅燈找半天。現在會印:

  ```
  warning: parity.config.json: unknown properties "tolerances.sizePix", "targets[0].widht"
           — ignored, so the default is in effect. Check the spelling against docs/config-schema.md
  ```

  **陣列元素也會檢查,而且指出是第幾筆**(`targets[0].widht`)——`targets` 與 `accept` 每一筆
  都要寫 route / frame / width / height,那正是最容易打錯的地方。

  刻意**不**檢查 `auth.headers`(鍵是你自訂的 HTTP 標頭名)與 `targets[].steps`(自由格式,
  而且它本來就有自己的硬驗證)。檢查它們會把你每一個合法的鍵都當成拼錯。

  ⚠ **為什麼是警告而不是錯誤**:改成載入失敗,會讓原本跑得動的設定檔突然變 exit 2 ——
  那是破壞「設定 schema」這個凍結面,要等 3.0。在那之前:照樣載入、照樣用預設值跑,
  但把拼錯的鍵講出來。警告印在 stderr,不影響報告輸出,MCP server 的 stdout 協定也不受影響。

## 2.5.2 — 2026-11-10

> **修正軟落差的一種誤報:文字元素的邊框跟自己底色同色時,不再報「1px → 0」。** 其他沒變,設定檔不用改。
> *Fix: a text element whose border matches its own background is no longer reported as "border 1px → 0". Nothing else changed.*

### 修正

- **文字元素的邊框不再誤報「1px → 0」。** 「邊框跟自己底色同色 = 看不見、算沒有邊框」這條規則,設計端遇到文字節點不套
  (文字節點的 Fill 是字色,不是底色),頁面那一邊卻照套——同一個元素兩邊答案不同。快照模式最明顯:底色與邊框同一個色
  (只差透明度)的小按鈕,設計端記 1px、頁面端算成 0。現在設計端是文字節點、頁面邊框又跟自己底色同色時,邊框不比
  (設計端判斷不了那條邊框看不看得見,寧可不比也不誤報)。作者網站 26 頁實測:5 頁 15 筆軟落差 → 0,沒有新增的落差。
  *Fix: a text node's border is no longer reported as "1px → 0" when the page's border matches its own background — the design
  side could not apply the same "invisible border" rule (a text node's fill is its text colour), so the two sides disagreed.*

## 2.5.1 — 2026-11-10

> **修正 `parity snapshot --target`:只重拍那一頁,不再把整份多頁快照換成那一頁。** 其他沒變,設定檔不用改。
> *Fix: `parity snapshot --target` refreezes just that page instead of replacing the whole multi-page snapshot. Nothing else changed.*

### 修正

- **`parity snapshot --target <route>` 不再把整份快照換成那一頁。** 以前多頁快照只重拍一頁,寫出來的檔案就只剩那一頁,
  其他頁從此沒有基準(作者網站 26 頁的基準變成 1 頁,靠 git 還原)。現在只換掉那一頁的 frame 和它的參考截圖(`x.{n}.png`),
  其他頁逐字不動;快照裡還沒有這個 route 就加在最後;既有檔是別頁的單頁快照,就變成兩頁(原本的 `x.png` 改名成 `x.0.png`)。
  穩定 id 白名單取聯集。合不了的情況在開瀏覽器之前就 exit 2,既有檔不動:
  - 2.5.0 以前拍的快照:記錄樣式的方式不同(沒寫的欄位是「沒量過」還是「預設值」,信封只有一個標記),混在一起舊頁面會憑空冒出落差。
    訊息請你不帶 `--target` 整份重拍一次。
  - 不是 `parity snapshot` 1.0 以後寫的檔(沒有 `schemaVersion` 的裸樹)。
  - 這頁現在測到每次載入都變的 id,而舊快照沒有白名單:名單要涵蓋每一頁,別頁沒重拍量不到(這個在擷取之後才知道)。
  - 同一個 route 有兩個以上的 target。

  沒有既有檔、或既有檔就是同一頁的單頁快照時,行為跟以前一樣。
  *`parity snapshot --target <route>` now refreezes only that page and keeps the other pages of an existing snapshot (and their
  reference screenshots) unchanged; previously it replaced the whole snapshot with the one page. Snapshots written before 2.5.0,
  bare design trees, and a page that newly has per-load random ids when the snapshot has no allowlist are refused with exit 2
  before anything is written; run `parity snapshot` without `--target` once.*

## 2.5.0 — 2026-11-09

> **配對更準、抓得更多、報告更好讀,另外多了五個新能力:AI agent 用的 MCP server、要登入的頁面與頁面狀態、`.fig` 檔(不走 Figma API)、
> 單筆落差寫原因收下、頁面端的 token 合規檢查。**
> - 配對:同名不再拿第一個、「框 + 字」對得到同一個元素、容器不停在太裡面、SVG 的 class 讀得到。論文評估語料(22 個非作者網站頁面)上,
>   照網頁 class 命名的設計稿,沒植入錯誤的頁面假落差 1,700 條 → 0;模擬 Figma 命名的,假落差 739 條 → 128 條。
> - 抓得更多:外框、文字相對關係、圖片變色、`lab()` 系列顏色、web font 沒載到、快照模式看整頁的多餘元件。
>   快照模式的移位直接抓到 8.5% → 51.9%、圖片變色 5.9% → 70.6%、多餘元件 26.4% → 100%。
> - 報告:相同落差併成一列、連帶的位移收在可能原因底下(元件不見那張表 1,596 列 → 374 列)。
> - 新能力:`parity mcp`(實驗性)、`auth` + `targets[].steps` + `parity login`、`designFile` 收 `.fig`、`accept`、`parity lint --page`。
>
> 設定檔不用改,六個凍結面都只有加法。用 `--baseline` 的專案請看下面的「升級必做」。
> *Matching is more accurate (false gaps on unmodified pages fell from 1,700 to 0 with class-named designs on the thesis corpus), more
> kinds of drift are caught (outlines, text relations, image colour shifts, `lab()` colours, unloaded web fonts, extras below the fold),
> the Markdown report groups identical gaps and folds knock-on shifts, and there are five new capabilities: an MCP server for AI agents,
> signed-in pages and page steps, Figma `.fig` files without the API, accepting single gaps with a reason, and `parity lint --page`.
> No config changes; every frozen interface only gained additions. `--baseline` users: see "upgrade required" below.*

**升級必做 (upgrade required):用 `--baseline` 的專案,升級後先跑一次 `parity check`,看結果再合併。** 圖層名配對改成唯一才配:
以前配錯的節點不再配,它們身上的落差會消失(算成修好了),節點改列進未配對清單(原因 `ambiguous-name`)。
如果設了 `gate.failOnUnmatched: ["*"]`,這些新的未配對節點會擋 gate;只想擋元件不見,改成 `["text-not-found"]`。
*If you use `--baseline`, run `parity check` once after upgrading and look before merging: a layer name now matches only when it is
unique, so nodes that used to be matched to the wrong element are now unmatched (`ambiguous-name`) and their diffs show as fixed.
With `gate.failOnUnmatched: ["*"]` those nodes fail the gate; use `["text-not-found"]` to fail only on missing elements.*
另外,畫成「框包一段字」的按鈕,框現在配得上了:它的背景色、內距、圓角、尺寸開始比,真的不一樣就會報,而且對基準來說是新增的。
*Frames that hold a single text (buttons drawn as a box around a label) now match, so their background, padding, corner radius and
size start being compared; real differences there are new to your baseline.*
用快照當設計來源、又用 `--baseline` 的專案:重拍快照之後,SVG 圖示節點的名字會從 `svg` 變成它的第一個 class,
基準的鍵含圖層名,所以這些列會算成「修好 + 新增」,重存基準就好。不重拍不受影響。
*Snapshot users with `--baseline`: after re-taking the snapshot, SVG icon nodes are named after their first class instead of `svg`;
baseline keys include the layer name, so re-save the baseline. Existing snapshots are unaffected.*
用 Tailwind v4 這類寫法的網站:顏色現在讀得懂了,文字色與背景色開始比,真的不一樣就會報(以前整頁幾乎都沒比);
以前讀不懂而報的「背景 (transparent)」會消失。
*Sites built with Tailwind v4 and similar: their colors are now readable, so text and background colors start being compared
(almost none were before), and the old false "background (transparent)" rows disappear.*

- **修正:圖層名對到好幾個同名元素時,不再拿第一個**(`report.json` 的 `unmatched[].reason` 多一個值 `ambiguous-name`,開放集合的加法;
  六面都沒動,配對規則演進,所以是 minor)。以前同名而且大小合理的元素有好幾個時,拿文件順序的第一個;配錯一個元素,它的每個屬性都報一條假落差。
  - 現在只有一個才配。有好幾個時先看**它在哪一區**(最近一個已配對的設計祖先 → 候選要在它配到的元素裡面),再看**裡面有什麼**
    (已配對的設計子孫 → 留下包住最多個的候選)。一個解開了可能成為別人的線索,所以反覆到沒有進展為止;順序固定,結果也固定。
    只用結構,不看座標。
  - 還分不出來就列為未配對,原因 `ambiguous-name`;主控台會提示加 `data-parity` 或寫進 `parity.map.json`。文字整頁都找不到的照舊是
    `text-not-found`。同名的都被別的節點配走了,照 2.4 以前的規則給原因。
  - **實測**(論文評估語料:22 個非作者網站頁面,同一份語料先跑 2.4.0 再跑這一版,只看基準頁):圖層名照網頁 class 命名的條件下,
    配錯 531 → 42、配對正確 5,361 → 5,408、基準頁的假硬落差 1,700 → 198、CI 會紅的頁面 19 → 10(共 22 頁),名字配對的正確率 72.0% → 99.5%。
    模擬 Figma 命名的條件下小幅改善(假硬落差 769 → 738)。**代價**:254 個原本靠順序剛好配對的節點改列 `ambiguous-name`,
    其中 203 個是同一層裡的同名兄弟(清單的每一列),只有順序分得出來;依「寧可漏報,不可誤報」不拿順序猜。
    植入錯誤的直接回報 715 → 724,其中尺寸 29 → 22、背景色 58 → 50 變少,就是落在這些節點上的案例。語料是模擬的,分數變好不等於真實 Figma 變準。
  - 匿名統計的 `unmatchedBy` 多一個 key `ambiguous-name`(收集站要先上線才能發這一版,協定的版本表記了一筆)。
  *A layer name now matches only when it is unique. When several plausibly sized elements carry the name, Parity keeps the ones inside
  the element its nearest matched ancestor got, then the ones holding the most of its matched content; still more than one → unmatched
  with the new reason `ambiguous-name` instead of the first in document order.*

- **新增:設計稿的「框 + 文字」可以對到網頁上同一個元素**(`nodes[].matchedBy` 多一個值 `auto-shared`,開放集合的加法;minor)。
  設計稿常把按鈕畫成一個框包一段字,網頁上只有一個 `<button>`:字配上之後框沒有元素可配,背景色、內距、圓角一個都比不到。
  - 只包一段字的框,從字配到的元素往外找大小對得上框的那一層:元素本身,或外面只包著它的 wrapper(碰到代表別的設計節點、
    或裡面有別的已配對節點的那層就停)。每一軸差 4px 或 10% 以內才算對得上,挑最接近的。
  - 挑到字的元素本身 → `auto-shared`,兩個設計節點共用一個元素:框比背景色、內距、圓角、尺寸,字比字體、顏色、內容
    (文字節點本來就不比尺寸與位置,所以這兩項不會重複報)。挑到 wrapper → `auto-container`。
  - **不配的情況**:沒有一層對得上;兩層一樣近(`<li><a>` 一樣大);字的元素裡面只有一個子元素、而且那一層也對得上框——
    代表字本身可能配到外層了,框跟上去只會把錯放大(評估語料實測抓到的:字配到 `<li>`,真正的是裡面一樣大的 `<a>`,
    沒擋的話會多 24 條假的內距落差)。框裡除了字還有別的東西,這一關不碰。
  - **報告裡兩個節點可以有同一個 `selector`**,消費端不能假設它唯一。`parity serve` 標成 `shared`。
  - **實測**(同一份評估語料,跟上一條修正之後比):模擬 Figma 命名的條件下,配對正確 3,742 → 4,125、配錯不變(232),
    `auto-shared` 359 個全部配對正確,框 + 字這類節點配對正確 636 → 995(共 1,654 個)。植入錯誤的直接回報:背景色 17 → 35、
    內距 8 → 14、圓角 10 → 18,整體 31.8% → 34.8%。基準頁假硬落差 738 → 739:多的那一條是框配對正確、但它的父容器配錯了
    (清單 #3 的問題),以前框沒配上,位置根本沒比。照網頁 class 命名的條件下沒有變化(那邊設計稿沒有拆層)。
  *A frame that holds nothing but one text now matches the element its text matched (`auto-shared`, the two design nodes share it) or
  the wrapper around it, whichever is closest to the frame's size; ties, no fit, or a single inner layer that fits as well leave it
  unmatched. Two report nodes can now share a selector.*

- **修正:容器推論不再停在太裡面那一層**(六面都沒動,`matchedBy` 仍是 `auto-container`;配對規則演進,minor)。
  以前配不到的容器一律配到「已配對子孫的最近共同祖先」,而那常常是有內距的卡片裡面再包一層的 wrapper:配錯一層,容器的寬高、
  內距、背景色全部報假落差。評估語料裡配錯的容器 235 個,229 個是答案在外面,多半就外面一層。
  - 現在從最近共同祖先往外,挑大小最接近設計框的那一層。碰到已經代表別的設計節點、或裡面有別的已配對節點的那層就停(那是更大的容器)。
  - 一樣近時留裡面那層:巢狀的同尺寸 wrapper 很常見,評估語料裡這時答案多半是裡面那層,也就是以前的結果。
  - 沒有一層過尺寸防線(面積差 16 倍以內)就不配——以前不檢查,評估語料裡這種全是配錯的。設計框沒有大小(手寫 JSON 不寫 box)時照舊。
  - **實測**(同一份評估語料,跟上一條之後比):照網頁 class 命名的條件下,容器配對正確率 79.0% → 97.6%、**基準頁假硬落差 198 → 0、
    CI 會紅的頁面 10 → 0**(共 22 頁)。模擬 Figma 命名的條件下,容器配對正確率 71.9% → 97.2%、配錯 232 → 52、基準頁假硬落差 739 → 128、
    CI 會紅的頁面 20 → 14。沒有任何原本配對正確的節點變錯。
  - **這一批三項合起來**(跟 2.4.0 比):照網頁 class 命名,配錯 531 → 11、基準頁假硬落差 1,700 → 0;模擬 Figma 命名,配對正確
    3,737 → 4,302、配錯 256 → 52、基準頁假硬落差 769 → 128。語料是模擬的,分數變好不等於真實 Figma 變準。
  *Container inference no longer stops at the lowest common ancestor: it walks outward and takes the layer closest to the design
  frame's size, stopping at a layer that stands for another design node or holds other matched content; ties keep the inner layer, and
  no plausibly sized layer leaves the container unmatched.*

- **修正:SVG 圖示的 class 讀得到了**(六面都沒動;擷取多讀到一個值,minor)。擷取端以前讀 `className`,
  SVG 元素的 `className` 不是字串(`SVGAnimatedString`),所以一律收成空的:行內 `<svg class="icon-search">` 這種圖示,
  圖層名永遠配不上。現在讀 `class` 屬性,HTML 元素讀到的值跟以前一樣;SVG 仍是葉子,裡面的 path/g 不展開。
  - 同名的圖示很常見(一整排 `icon`),所以這一項排在「唯一才配」之後:分不出來的照樣列 `ambiguous-name`,不會配錯。
  - 用快照當設計來源時,新拍的快照裡 SVG 節點的名字是第一個 class(以前是 `svg`);配對走 selector,不受影響。
  - **驗證**:真瀏覽器測試(`SvgLeafCaptureTests`)讀到兩顆圖示的 class,設計稿的 `icon-save` 配上那一顆、`icon-close` 不會搶。
    **論文評估語料量不到這一項**:語料的設計稿當初是用同一個寫法產生的(`02-base.mjs` 讀 `className`),所以 SVG 圖層一律叫 `svg`,
    頁面上沒有任何元素的 class 是 `svg`,修前修後都配不上;跑下來數字完全沒變。
  *SVG classes are now captured (the capture read `className`, which is an `SVGAnimatedString` on SVG elements, so inline icons could
  never match a layer name). Same-named icons stay `ambiguous-name` instead of being guessed. In new snapshots, SVG nodes are named after
  their first class instead of `svg`.*

- **修正:`oklab()`、`lab()`、`lch()` 的顏色讀得懂了;真的讀不懂的不再當成透明,而且會說一聲**(六面都沒動;量測語意演進,minor)。
  Chromium 的計算值保留原本的色彩空間:Tailwind v4 的文字色、背景色常是 `lab()`,半透明色與 `color-mix()` 是 `oklab(… / 0.5)`。
  以前這些一律讀不懂,顏色就當成沒有:字色不比,背景則落到「(transparent)」報成一條假落差,陰影與漸層被當成不存在。
  - 多讀 `oklab()`、`lab()`、`lch()`、`none` 分量(CSS Color 4:這個分量沒有值,算 0)、`color(srgb-linear | xyz | xyz-d65 | xyz-d50 …)`。
    換算照 CSS Color 4 的參考矩陣(lab 用 D50 白點,Bradford 轉 D65);期望值是 Chromium 156 自己換算的結果,每個頻道差 1 以內。
  - 還讀不懂的(`color(rec2020 …)`、`color(a98-rgb …)`、`color(prophoto-rgb …)`):擷取端記下來,比對跳過那一項——背景不報透明、
    陰影與漸層整項不比——`check` 在 stderr 印一行:配上的元素裡有幾個顏色沒比、舉一個例子。
  - **實測**:論文評估語料裡的 Tailwind 首頁(1,708 個節點),用這一版拍快照,讀得到顏色的節點從 38 個變 822 個;Bootstrap 首頁
    (用 rgb)兩版一樣。**評估語料的分數量不到這一項**:語料的設計稿當初也讀不懂這些顏色(`03-cases.mjs` 的 `parseBg`),那些元素沒有填色、
    也沒被拿來植入背景色錯誤,所以修前修後分數完全一樣。正確性靠真瀏覽器測試(`ColorCaptureTests`)與換算測試驗。
  *`oklab()`, `lab()`, `lch()`, `none` components and `color(srgb-linear | xyz …)` are now read (Chromium keeps the authored color
  space, so Tailwind v4 colors arrive as `lab()` and `oklab(… / 0.5)`). Colors that still cannot be read are skipped instead of being
  treated as transparent, and `check` says how many on stderr. On the thesis corpus's Tailwind home page, nodes with a readable color
  went from 38 to 822 of 1,708.*

- **新增:外框(CSS `outline`)的比對**(`diffs[].prop` 多 `outlineWidth`、`outlineColor`,都是軟落差:不扣分、不擋、`--baseline` 不算新增;
  快照信封多 `styleDefaultsVersion`;minor)。外框不佔版面,以前完全沒比:論文評估的快照模式在 22 個元素上加外框,一個都沒發現。
  - 照邊框的形狀:先比粗細(沒有外框 = 0),一樣粗才比顏色。擷取端 `outline-style: none` 或顏色透明算 0。
  - **快照**照實記錄頁面上的外框。2.5.0 以前拍的快照根本沒量過外框,不能把「沒寫」當成「沒有外框」,否則頁面上本來就有的外框
    會被報成新增——所以快照信封多一欄 `styleDefaultsVersion`(這一版寫 2):沒有這欄的舊快照,外框是「不知道」,不比。
    重拍一次快照就會開始比。
  - **Figma 沒有獨立的外框**:外側 stroke 被寫成 `border`、`outline`、`box-shadow` 都有(Dev Mode 顯示 border,也有轉碼工具轉成 box-shadow)。
    所以 Figma 節點只在「方框沒有任何看得見的 stroke」時說「沒有外框」,頁面上卻有外框才提醒;有 stroke 的不比,不猜它被寫成什麼。
  - **實測**(論文評估語料的快照模式,22 頁、植入錯誤照舊):加外框的 22 個案例 **22 個都報 `outlineWidth`**(以前 0 個);
    「其他樣式」這一類的直接回報 69.7% → 91.9%。沒有植入錯誤的基準頁沒有任何外框的提醒。
  - 匿名統計:`outlineWidth` 進長度家族、`outlineColor` 進顏色家族(收集站要先上線才能發這一版)。
  *CSS `outline` is now compared (soft: `outlineWidth`, then `outlineColor` when the widths match). Snapshots record it; snapshots taken
  before 2.5.0 never measured it, so the new `styleDefaultsVersion` envelope field keeps it unknown for them instead of reading "no
  outline". A Figma node only says "no outline" when it is a box with no visible stroke. On the thesis corpus in snapshot mode, injected
  outlines went from 0/22 to 22/22 reported.*

- **文件:更正「快照模式不會出現 `childOrder`」**(行為沒變)。`docs/野生實查-2026-11-05-新比對項目.md` 這樣寫,但論文評估的快照模式把子元件
  對調,107 個案例有 24 個報了 `childOrder`。原因:子元件順序對「自動排版**或有內距**」的容器都比,而快照會記有內距容器的 padding。
  會一直不出現的只有對齊(`mainAxisOffset`、`crossAxisOffset`),那要自動排版資訊。實查文件與兩份 README 的說明已更正,
  `StructuralDiffTests` 補了快照模式的兩條。
  *Docs: snapshots do report `childOrder` for containers with padding (child order is compared for auto-layout or padded containers);
  only alignment needs auto-layout and never appears in snapshot mode.*

- **新增:web font 沒載到時會說**(`report.json` 每份報告多 `fontsNotLoaded`,null 照樣寫出;minor)。字型載不到時瀏覽器改用系統字型,
  文字寬度、換行、位置全跟著變,一頁的落差可能全是這一個原因——作品集的守門就這樣整批誤報過。以前完全看不出來。
  - 擷取前先等 `document.fonts.ready`(最多 3 秒,也順便讓還在載的字型載完),列出頁面要用、卻是 `error` 或還在 `loading` 的字型
    (「字型名 粗細 樣式」,最多 20 個)。宣告了沒用到的不會下載,不列。
  - `check` 每頁多一行黃字 ⚠、Markdown 報告(PR 留言)最上面多一行 ⚠,字型名來自頁面的 CSS,一律包進程式碼區段。**不影響 gate 與分數**:
    字型沒載到是量測條件壞了,不是設計落差,混進 gate 只會讓兩件事分不開。
  - **實測**:把作品集建置產物裡的字型資料夾暫時改名,重現當年的事故:守門照樣 GATE FAIL(99/100),但 26 頁每一頁都印出沒載到的字型
    (Noto Sans TC、Noto Serif TC、Fraunces、Space Mono),一眼就知道原因。
  *`fontsNotLoaded` lists web fonts the page uses that failed to load (capture waits up to 3 s for `document.fonts.ready`). `check` and
  the Markdown report warn that text was measured with a fallback font. It never affects the gate or the score.*

- **新增:文字的相對關係**(`diffs[].prop` 多 `relation`,軟落差;minor)。文字的位置刻意不比 px(Figma 的文字框跟瀏覽器的不一樣,比了狂誤報),
  所以文字被移走以前大多看不出來(論文評估的快照模式只抓到 8.5%)。改比關係(X-PERT、Galen 的做法):
  - 自由擺放的容器裡,同一層、至少一個是文字的兩個兄弟:設計稿裡明確分開(隔 `PositionPx` 以上)、頁面上明確反過來才報,
    例如期望 `below Title`、實際 `above Title`。只是靠近、部分重疊都不報。報在相對父層位移較大的那一個(比較可能是被移動的),每個節點最多一條。
    自動排版或有內距的容器已經比 `childOrder`,不重複。
  - 文字整個跑出容器(跟容器的框完全沒有交集)也報:`inside Card` → `outside Card`。只是溢出一點不算;一個容器有兩段以上、
    而且至少一半的文字同時跑出去,比較可能是容器自己配錯了元素,一條都不報(評估語料實測:一個配錯的容器底下 13 段字全被報出來)。
  - **限制**:只移動、關係都沒變的照樣抓不到(Galen 論文實測這種漏報超過 30%)。
  - **實測**(論文評估語料,植入照舊):移位錯誤的直接回報,快照模式 8.5% → **51.9%**;照網頁 class 命名 0 → 22 個、模擬 Figma 命名 1 → 19 個(共 106 個)。
    硬落差、紅燈頁都沒變;沒植入錯誤的基準頁,照網頁 class 命名不多任何提醒,模擬 Figma 命名多 1 條(落在一個本來就配錯的節點上),
    快照模式多 6 條(pydocs 的版本選單在拍快照與檢查之間被頁面的腳本從頁尾搬到頁首,頁面真的不一樣)。
  - 匿名統計:`relation` 進無量值家族(只有條數)。
  *Text nodes are now compared on relations instead of pixels: two siblings (at least one text) clearly apart in the design and clearly
  the other way round on the page, or a text that ends up entirely outside its container, give a soft `relation` diff. On the thesis
  corpus, injected moves reported in snapshot mode went from 8.5% to 51.9%.*

- **改進:Markdown 報告(PR 留言)把根本原因放前面**(只改呈現:`report.json`、gate、分數、主控台都不變)。一個元件不見,下面全被推動,
  報告列出一大串,真正的原因埋在裡面;一個 token 錯了,幾十個元素各一列洗版。
  - **相同落差併成一列**:同一頁屬性、期望、實際、嚴重度都一樣的,寫成「3 elements: `A`, `B`, `C`」(超過 3 個列前三個加「…」)。
  - **連帶影響收成一組**:一頁裡有可能的根本原因(文字整頁找不到的元件、尺寸／換行數／字級／行高／內距／間距改變、被推出容器的文字),
    這一頁的位移(`offsetX`、`offsetY`、容器對齊)就收進後面一組可摺疊的「Position shifts that may be knock-on effects」,
    開頭先列出那些原因(最多 3 個)。沒有這種原因的頁面,位移照舊留在主表:那可能就是真的移位。
  - 「整頁找不到」才算原因,一般的未配對不算:基準頁本來就有上千個配不到的節點,算進去等於每頁都有原因。
  - **實測**(論文評估語料照網頁 class 命名的報告,用 `parity report` 改前改後各產生一次):主表列數,元件不見 107 案 1,596 → 374、
    尺寸改變 102 案 1,206 → 339、背景色 97 案 1,472 → 287,大部分來自相同落差併列。
  *The Markdown report merges identical gaps on several elements into one row and, when a page has a likely root cause (an element
  whose text is nowhere on the page, a size, line-count, font-size or padding change, a text pushed out of its container), moves that
  page's position shifts into a collapsed knock-on group listed after the causes. `report.json` and the gate are unchanged.*

- **修正:圖片的顏色偏掉抓得到了**(`diffs[].prop` 多 `imageColor`;`image` 的意思變窄;都是軟落差,minor)。以前「內容差多少」和「顏色差多少」
  合成一個分數、共用 10% 門檻,圖片顏色偏掉多半過不了(論文評估:色相轉 30° 只抓到 5.9%)。
  - 現在分開判斷、分開報:明暗結構差超過 10% → `image`(內容換了);結構一樣、8×8 格平均色差(CIEDE2000)超過 3 → `imageColor`(顏色偏了)。
    內容換了就不另報顏色。純色圖只換了顏色(藍換紅)算 `imageColor`,以前是 `image`。
  - **門檻怎麼定的**:重新壓成 JPEG 品質 30～90 的平均色差是 0.1～0.51、縮放 0.01～0.03;色相轉 10° 約 3.6、30° 約 10.8。門檻 3 比最狠的壓縮高六倍,
    換壓縮格式照樣不算落差(測試涵蓋品質 30、50、90)。
  - **實測**(論文評估語料的快照模式,`compare.images: soft`):圖片變色 68 案 **5.9% → 70.6%**;圖片換錯 69 案維持 98.6%;沒植入錯誤的基準頁
    沒有任何圖片提醒。良性變化(加橫幅、換字型、改行高、改視窗寬度)每種多 2～5 條 `imageColor`:版面一動,圖片裁切的位置跟著偏,
    原本的 `image` 在這些情況就有 82～89 條。
  *`image` now means the content changed (structure differs by more than 10%); a color shift with the same structure is a new soft
  `imageColor` diff (average CIEDE2000 over an 8×8 grid above 3; JPEG recompression stays near 0.5). Injected 30° hue shifts reported on
  the thesis corpus went from 5.9% to 70.6%.*

- **修正:快照模式的 `compare.extras` 看整頁,不只第一個畫面**(六面都沒動;`extras` 找得更完整,minor)。以前只找渲染視窗裡的元素,
  快照的 frame 高度是拍照當時的視窗,往下捲才看得到的多餘元件幾乎全漏(論文評估:落在第一個畫面以下的 82 個只抓到 1 個)。
  - 現在搜尋範圍往下延伸到設計稿最下面那個節點的底部。快照拍的是整頁,所以整頁都找;只畫一個螢幕的 Figma frame 照舊只找那個螢幕——
    設計稿沒畫到的地方沒有東西可對照,全列成「多餘」只會淹沒報告。
  - **實測**(論文評估語料的快照模式):植入的多餘元件 110 案 **26.4% → 100%**;沒植入錯誤的基準頁仍是 0 個;良性變化(換字型、改行高、
    改視窗寬度等)列出的數量跟以前一樣,只有「頁面頂端加一條橫幅」那組照常列出那條橫幅。
  *In snapshot mode `compare.extras` now searches down to the bottom of the design's content instead of the first screen only.
  Injected extra elements found on the thesis corpus went from 26.4% to 100%, with no new items on the unchanged pages.*

- **新增:設定檔 `accept`,一條一條收下落差、每條寫原因**(設定多一個 key、`report.json` 的落差多一個選填 key,都是加法;minor)。
  以前只有兩種做法:`ignore` 讓整個元素不比,baseline 一次收下全部落差、也不說為什麼。設計師同意「標題改 18px」這種決定沒地方記。
  - 每條寫 `layer` + `prop` + `reason`(必填),可以再用 `route`、`selector`、`actual` 收窄。寫了 `actual`,收下的是那個值:頁面又改了,落差就回來。
  - 收下的落差照樣留在報告裡,標成 soft 並寫原因(`"accepted": "<原因>"`):不擋 gate、不扣分、`--baseline` 不算新增,嚴重度照實留著。
    `check` 印 `[accepted: <原因>]`;Markdown 報告把它移出主表、收進折疊的「Accepted gaps」一節。
  - 沒收下的落差不寫 `accepted` 這個 key:沒用 `accept` 的設定檔,`report.json` 一個位元組都不變。
  - 拼錯的屬性名、沒寫原因,載入時就報錯(exit 2)。掃過的頁面上什麼都沒對到的條目,stderr 說一聲(落差修好了或值變了),免得它之後默默收下別的落差。
  - `parity bug-report` 的設定摘要多一行條數(`accept rules: n`),不帶圖層名與原因。匿名統計不變。
  - 舊版 Parity 不認得 `accept`(設定檔多的 key 一律忽略),收下的落差在舊版會照擋。
  *New `accept` config section: accept single gaps one at a time, each with a required reason, optionally narrowed by route, selector
  and the exact actual value. Accepted gaps stay in the report as soft gaps with an `accepted` reason — they never gate, cost no points
  and are not new against a baseline. Entries that match nothing on a scanned page get a note.*

- **新增(實驗性):`parity mcp`,讓 AI agent 自己拿設計稿驗收**(新指令;六面都沒動,minor)。在 stdin/stdout 跑 MCP server,
  三個工具:`parity_list_targets`(設定檔的頁面與 gate,不開瀏覽器)、`parity_check`(跑 check,回結論、分數、最重要的落差與建議修法、
  下一步)、`parity_get_report`(不重跑,翻上一份報告,可以篩 route、屬性、最低嚴重度)。agent 不必帶設計資料,用的是專案自己的設定檔。
  - 結論與 `parity check` 一致:`pass` / `fail` / `untrusted` 對應 exit code 0 / 1 / 3,`baseline: true` 走回歸模式;會寫 `.parity/report.json`。
  - 回應不只給結果:每個結果帶 `next` 一句話講下一步,清單只列前 20 筆(可調,最多 200)。參數錯、設定檔壞、瀏覽器沒裝回工具錯誤(`isError`)
    並附提示;工具名不認得、參數形狀不對才是協定錯誤(-32602)。
  - 兩個 MCP 世代都接:2026-07-28(沒有握手、`server/discover`、`_meta` 帶版本,不認得的版本回 -32022)與 2025-11-25 以前的 `initialize`。
  - stdout 只有協定訊息:啟動時把 Console.Out 整個轉到 stderr,掃描途中的任何輸出都進 stderr。
  - **MCP 跑的 check 不送匿名統計**:agent 每改一次就重跑一次,同一個專案會被重複計數。
  - **實驗性**:跟 `parity push` 一樣不在凍結範圍內,標記穩定之前工具名、參數與結果欄位可能在 minor 版變動。
  *New, experimental: `parity mcp` runs an MCP server on stdio with three tools — list targets, run a check (verdict, score, top gaps
  with fixes, next step) and page through the last report — so an AI agent can verify its UI changes against the design. Speaks both the
  2026-07-28 revision and the older `initialize` handshake. Checks run through it never send usage statistics.*

- **新增:要登入的頁面與頁面狀態**(設定多 `auth` 與 `targets[].steps`、CLI 多 `parity login`,都是加法;minor)。
  以前要量登入後的頁面只能用 `cdp:` 接一個自己開好的瀏覽器;點了才打開的選單、第二個分頁根本量不到。
  - `parity login`:Parity 開一個看得見的瀏覽器,你自己登入、回終端機按 Enter,cookie 與 localStorage 存成 Playwright 的 storage state
    (預設 `.parity/auth.json`)。設定檔寫 `"auth": { "storageState": "…" }`,之後每一頁開之前都先載入。密碼不經過 Parity;
    存下來的檔就是登入狀態,git 沒忽略它時會警告。
  - `auth.headers`:每個請求多帶的標頭(例如 Authorization),值可寫 `env:NAME`。
  - `targets[].steps`:頁面載完、量測之前依序執行 `click`、`hover`、`fill`(值可寫 `env:NAME`)、`press`、`waitFor`、`wait`。
    `check`、`snapshot`、`baseline save`、`serve`、`parity mcp` 都套,快照與之後的 check 看到同一個狀態。每步最多等 10 秒;失敗就 exit 2、
    說是第幾步(不印 fill 的值)。寫錯的步驟載入時就 exit 2。
  - `cdp:` 的 target 不套 `auth`,有 `steps` 是設定錯誤(不在使用者活著的 app 裡亂點)。
  - `parity bug-report` 的設定摘要多一行:有沒有 storageState、幾個標頭、幾個 target 有步驟——不帶路徑、標頭名或值、selector。
  *New: pages behind a login and pages in a particular state. `parity login` opens a browser for you to sign in and saves the session as a
  Playwright storage state that `auth.storageState` loads before every page; `auth.headers` adds headers (values may be `env:NAME`);
  `targets[].steps` (click, hover, fill, press, waitFor, wait) put the page in the state to measure, for check, snapshot, baseline, serve
  and mcp alike.*

- **新增:`parity lint --page`,檢查做出來的頁面有沒有守 design token**(lint 多一個旗標,加法;minor)。以前 `parity lint` 只看設計稿,
  設計稿用對了 token,頁面照樣可能在旁邊手寫一個相近的色碼。
  - 開每個 target(視窗、`auth`、`steps` 跟 `check` 一樣),看每個看得見的元素實際用到的文字色、背景、邊框色、字級、內距、圓角,
    對 `tokensFile`。不需要配對。同一個值只報一次,附元素數與最多三個例子。
  - 分兩級:**near miss**(離顏色 token ΔE 6 以內、或離尺寸 token 2px 以內且不超過值的四分之一)幾乎一定是手滑,會擋(exit 1)並說該用哪個
    token;**off token**(附近沒有 token)只列出——真實頁面有第三方元件與 token 檔沒收的值,全擋的話這個檢查會一直紅。
  - token 色降透明度算用了那個 token(作品集實測:分隔線 `rgba(ink, .14)` 以前整頁都是假的 near miss)。尺寸 token 看名字分種類
    (`font`/`text`/`type`、`radius`/`rounded`/`corner`、`space`/`gap`/`pad`…),字級不會被說成「改用 space-5」;某一類沒有 token 就不檢查。
  - 設計 lint 的判定不變,離 token 很近的違規多標一個 `[near miss]`。
  - **實測**(作品集三頁 616 個元素,CSS 變數當 token):兩個 near miss(同一個寫死的程式碼卡片標題列)、十二個 off token,全是寫死在頁面
    CSS 裡的顏色;離線示範抓到刻意做壞的 30px 標題(token 是 32px)。
  *New: `parity lint --page` checks the colors and sizes the rendered page actually uses against `tokensFile`, grouped by value. Values a
  hair away from a token are near misses and fail (exit 1) with the token to use; other off-token values are listed. Token colors at
  reduced opacity count as the token, and size tokens are matched by kind from their names.*

- **新增:Figma 的 `.fig` 檔當設計來源,完全不走 API**(`designFile` 多收一種檔;六面都沒動,minor)。免費方案的 Figma API 額度很少
  (檢視/協作席位一個月只有幾次讀檔),CI 每次從空的快取開始、每跑一次都再用一次。在 Figma「另存本機副本」存下 `.fig`,設定檔寫
  `"designFile": "design.fig"`,frame 照舊用 Figma 網址的 node-id。
  - 讀法:`.fig` 是 ZIP 裡的 `canvas.fig`(或直接就是它):`fig-kiwi` 標頭、版本、zstd 或 deflate 壓縮的 Kiwi schema 與資料。schema 從檔案本身讀,
    Figma 加了欄位也讀得出來;格式不是 Figma 公開的(參考了 figma-audit 的逆向結果,MIT)。
  - 轉成跟 REST 回傳一樣的節點形狀,再走既有的 Figma 解析——兩條來源的比對規則只有一份。元件實例從元件展開,套覆寫(路徑只在穿過巢狀實例時多一段)、
    替換元件(instance swap)與 Figma 算好的衍生尺寸;填色、邊框、陰影、文字以引用的樣式為準(節點存的是快取,可能是舊的)。
  - **實測**(Ant Design 社群檔,77,711 個節點,格式版本 101,拿 Figma 外掛 API 讀到的值逐節點比):四個 frame 共 1,977 個節點,節點、文字內容與樣式、
    auto-layout、圓角、填色全部一致(六段混色文字無法比);位置與大小 90% 完全一致、95% 在 1px 內。校準時修掉的:樣式快取、覆寫範圍、元件屬性繼承、
    instance swap、沒存的右/下內距是 0、`SPACE_EVENLY` 就是 space-between、Heavy 是 800、四角相同算單一圓角、空的樣式就是沒有填色。
  - **已知限制**:`.fig` 存的是 Figma 最後一次算好的版面。元件在實例排好之後又改了,Figma 開檔時會重新排版,檔案裡的尺寸卻是舊的——
    實測一個 frame 284 個節點裡 71 個差超過 10px。README 有說明怎麼認、怎麼避開。
  - frame id 寫錯時列出檔案裡的 frame;版本太舊、讀不懂時明講並提示改用 API 或快照。統計的 `designSource` 照樣是 `figma`(協定不變)。
  - 新相依:ZstdSharp.Port 0.8.8(MIT,Zstandard 的 C# 移植;THIRD-PARTY-NOTICES 已補 Zstandard 的 BSD 授權)。
  *New: a Figma `.fig` file (File → Save local copy) works as `designFile`, with no API calls. It is converted to the same node shape the
  REST API returns — instances expanded with overrides and swaps, styles resolved — so the comparison rules are shared. Measured against
  Figma's own values on 1,977 nodes: structure, text, auto-layout, radii and fills matched; positions 90% exact, 95% within 1px. Known
  limit: layout cached in the file can be stale where components changed after the fact.*

- **文件:README 的定位改寫**(只改文件)。舊的說法「Parity 獨有的是『免費 × 可自動化』」已經不精確:Loupe、figma-audit 也是 MIT,
  figma-audit 能用腳本跑,DesignLatch 對手寫規則會回非 0 的 exit code。比較表依 2026-11 的查證重寫,差異點改成別人沒有湊在一起的
  CI 這一整圈:GitHub Action + 原地更新的 PR 留言 + 只擋新增落差的 baseline + 跟 Figma 自動配對;每一塊各是誰也有,照實寫在下面。
  「成果一覽」的設計來源改成 5 種(加 `.fig`),比對維度補上軟落差。
  *Docs: the README's positioning no longer claims "free × automatable" is unique. The comparison was re-checked in 2026-11; what no
  other tool combines is the CI loop — GitHub Action, in-place PR comment, a baseline that gates only new gaps, automatic Figma matching.*

## 2.4.0 — 2026-11-09

> **內距由子元素的 margin 撐出來時不再誤報;npm 發版不再有裝不起來的空窗。** 設計稿的 padding 在頁面上寫成裡面元素的 margin、
> 畫面一樣時,之前會報 4 條 critical 落差擋下 CI,現在不報;真的少了內距照樣抓得到。設定檔不用改,`report.json`、exit code 都不變。
> *Padding that a child's margin provides instead (same picture) no longer fails the gate, while padding that is really missing still
> does; the npm entry package now waits until every platform package can be downloaded. No config changes; `report.json` and exit
> codes are unchanged.*

**升級必做 (upgrade required):用 `--baseline` 的專案,升級後先跑一次 `parity check`,看結果再合併。** 內距的比法放寬了:
容器的 padding 改由子元素的 margin 撐出來、畫面一樣時不再報落差。之前因此記在基準裡的 padding 落差會消失(算成修好了);
想清掉舊列就重存基準。設定檔不用改。
*If you use `--baseline`, run `parity check` once after upgrading and look before merging: padding that a child's margin provides
instead (same picture) no longer reports, so such padding rows in your baseline now show as fixed. Re-save the baseline to drop them.*

- **修正:內距由子元素的 margin 撐出來時不再誤報**(none;六面都沒動,量測語意演進,所以是 minor)。設計稿(Figma auto-layout)的 padding
  在頁面上常寫成 `padding: 0` 加上裡面元素的 `margin`,畫面一樣,但 Parity 只讀容器的 CSS padding:缺口實驗室的同一顆按鈕
  (`GapLabTests` 的 E1)報 4 條 critical 的 padding 落差、exit 1,違反「寧可漏報,不可誤報」。
  - 現在某一邊對不上時,看最靠近那一邊的子元素(用邊框算,不是 margin 框):padding 加上它那一邊的 margin 剛好等於設計值,
    而且那段 margin 真的在容器裡(子元素離容器的內距邊至少有那麼遠),就不報。只解釋差額,本來就對的邊不看 margin。
  - **照樣報的**:margin 補不足差額;區塊容器裡第一個子元素的 margin 穿出容器外(margin collapse,computed 值照樣是 12px,
    但裡面沒有留白,所以只信幾何);兩個子元素一個貼邊;只有 absolute／fixed 或零面積的子元素;文字直接寫在容器裡。
    `DiffEngineTests` 逐條鎖住,E1-control(padding 拿掉、沒有補)照樣 exit 1。
  - 對不上時報告照舊印 CSS 的 padding,不是 padding + margin。容器對齊(軟落差)的「padding 不一樣就跳過」也改用同一個等效值。
  - 擷取端多讀四邊的 margin(`RenderedNode.Margin`);`report.json`、快照、基準的格式都沒變。
  *Padding built from a child's margin (same picture) no longer reports a gap. An edge counts as padding plus the margin of the child
  nearest it only when the sum matches the design and the margin really sits inside the container; a margin that collapses out of a
  block container still reports. When it doesn't match, the report shows the CSS padding as before.*

- **修正:npm 通路發版時不再有裝不起來的空窗**(none;六面都沒動)。入口套件 `cornhsu-parity` 原本在平台子套件發完就立刻發佈,
  而子套件要同步一段時間才裝得起來:2.3.1 的 `win32-x64` 有一小時裝不起來,這段時間 `npm install` 不報錯,一執行才 exit 2,`npx` 還會把半成品留在快取。
  - 現在等每個平台的壓縮檔都下載得到,才發佈入口套件(`scripts/publish-npm-packages.sh`)。**代價**:npm 通路會比 NuGet 晚上架,最多再等 3 小時;逾時的話入口套件不發,使用者還是裝到上一版。
  - 這是從發版機器看出去的,npm 的 CDN 各地不一定同步,所以只能縮小空窗,不保證全世界同時到。
  - 啟動腳本的錯誤訊息說明 npm 為什麼會跳過子套件。透過 `npx` 執行時改印要刪掉的快取資料夾,因為 `npm install` 修不到它。
  *The npm entry package now waits until every platform tarball can be downloaded, so a release no longer has a window where `npm install` silently skips the
  platform package. The npm channel can lag NuGet by up to 3 hours. When the platform package is missing under `npx`, the error names the cached folder to delete.*

## 2.3.1 — 2026-11-06

> **安全修正:設計稿的圖層名不會再變成 PR 留言裡的連結、圖片或 @ 提及。** 把 Markdown 報告貼到 PR 的專案(Action 的 `comment`、`check --md`、`parity report`)建議升級。
> 設定檔不用改,`report.json`、exit code、主控台輸出都不變。
> *Security fix: design layer names can no longer turn into links, images or @mentions in a PR comment. Upgrade if you post the Markdown report to pull
> requests (the Action's `comment`, `check --md`, `parity report`). No config changes; `report.json`, exit codes and console output are unchanged.*

- **安全:Markdown 報告裡來自資料的字串一律放進程式碼區段**(none;六面都沒動,所以是 patch)。報告會貼成 PR 留言,而圖層名不是工具寫的:
  能改 Figma 圖層名、設計檔、快照頁面的 id、`report.json` 或基準的人都改得到。影響是留言裡出現假連結、外部圖片或多餘的通知,可以拿來釣魚;不會執行程式,這段也碰不到 token。
  - **2.3.0 新增的**:`gate.failOnUnmatched` 的警示把圖層名原樣放進 Markdown,`[x](https://…)`、`![x](https://…)`、`@someone` 都會生效。有設這個選項才會發生。
  - **更早就有的**:落差表、未配對清單、基準變動清單的圖層名雖然包在反引號裡,名字帶反引號就跳得出來。route、屬性名與未配對原因原本完全沒防。
  - **實際交給 GitHub 渲染比對過**:同一份惡意報告,修前 7 個連結、2 張圖片、1 個提及,修後都是 0。
  - **看得到的差別**:警示裡的圖層名變成程式碼樣式。一般的 route、屬性名、未配對原因照舊,有特殊字元時才變成程式碼樣式。超過 200 字元的圖層名從中間截斷。
  *Strings that come from data now always stay inside code spans in the Markdown report, the only place GitHub does not process links, images, mentions and HTML.
  Visible changes: layer names in the gate note are shown as code, and layer names over 200 characters are cut in the middle. Ordinary routes, property names and reasons look the same.*

## 2.3.0 — 2026-11-06

> **多比 16 個項目,元件不見也能擋 PR。** 文字內容、子元件順序、容器對齊、換行數、邊框、陰影、漸層、透明度、文字樣式都會比了,
> 圖片內容可以選擇打開(`compare.images`)。這些全部先做成軟落差:會列出、不扣分、不擋。頁面少了一個元件現在有自己的未配對原因
> `text-not-found`,可以用 `gate.failOnUnmatched` 擋;`compare.extras` 則列出設計稿沒有的頁面元素。設定檔不用改。
> *Parity now compares 16 more things: text content, child order, container alignment, line count, borders, shadows, gradients, opacity
> and text styles, plus image content if you turn it on (`compare.images`). All are soft gaps: reported, never gated, no score impact.
> A missing component now has its own unmatched reason, `text-not-found`, which `gate.failOnUnmatched` can turn into a failure, and
> `compare.extras` lists page elements the design does not have. No config changes needed.*

**升級必做 (upgrade required):升級後先跑一次 `parity check`,看結果再合併。** 文字配對放寬了:設計稿手動斷行的中文、直引號對彎引號、
被行內元素拆開的文字,原本配不上,現在配得上,也開始比屬性。配對率會上升,原本看不到的硬落差會出現,可能讓既有專案轉紅
(`--baseline` 也算新增)。落差是真的就修;要接受現況就重存基準。Chromium 沒有換版,不用重跑 `install-browser`。
*After upgrading, run `parity check` once and review the result. Text pairing is more forgiving: hand-wrapped text, straight versus curly
quotes and text split by inline elements now pair, and paired nodes get compared, so new hard gaps can appear and turn a project red (with
`--baseline` too). Fix real gaps, or re-save the baseline to accept them. Chromium did not change, so `install-browser` is not needed.*

另外兩件事不一定要動,但要知道:

- **文字不一樣時,兩邊的文字會寫進 `report.json` 與 Markdown 報告**(每段最多 120 字元):報告送到哪裡,這些文字就到哪裡。
  不想要就設 `"compare": { "text": "none" }`。*When text differs, up to 120 characters of both texts go into `report.json` and the Markdown report; set `"compare": { "text": "none" }` to opt out.*
- **舊快照沒有新屬性的值,那些項目不比**,不必重拍,要比就重拍一次。*Old snapshots do not have the new values, so those comparisons are skipped until you re-capture.*

**這一版的變動 (what changed):**

- **新增:元件不見可以選擇性地擋 PR——未配對原因 `text-not-found` 與設定 `gate.failOnUnmatched`**(面 1、2、4 都是加法,minor)。
  頁面少了一個元件時,原本 `check` 是 exit 0、只列在未配對清單;唯一擋得住的 `gate.minMatchRate: 1` 連單純配不到的也一起擋,
  而且是 exit 3。
  - **`text-not-found`**(`unmatched[].reason` 的新值):設計稿的文字節點,文字整頁都找不到——元件不見,
    或文案被改掉。比對不分大小寫,忽略所有空白與看不見的格式字元,彎引號視同直引號,所以設計稿手動斷行的中文、靠 margin 隔開的行內元素
    不會被誤標。原本跟「有多個同文字分不出來」混在 `ambiguous-or-missing-text` 裡;圖層名正規化後是空字串的文字節點原本一律
    `no-anchor`,文字真的不見時現在也是 `text-not-found`。文字在、但對不到單一元素時照舊。
  - **整頁文字**:擷取端多收一份頁面文字,只給這個判斷用,不進 `report.json`、快照、統計或 bug-report。
    `document.body.innerText` 看不到的另外補上(Chromium 實測):open shadow root、同源 iframe、`<input>`/`<textarea>` 的值與
    placeholder、`::before`/`::after` 的 content、`<img alt>`;隱藏的文字與密碼欄位的值不收。跨域 iframe、closed shadow root、
    canvas 與沒有 `alt` 的圖片裡的字讀不到,算「找不到」(README 寫明)。
  - **`gate.failOnUnmatched`**(選填,預設 `[]`):要擋的原因清單,`["*"]` = 全部。命中 → GATE FAIL(exit 1),原因那一行列出被擋的圖層;
    配對可信度仍然優先(exit 3 不變)。拼錯的原因、`null` 在載入時 exit 2。`check`、`parity report`、`parity push`(重算)、`parity serve`
    都套用;**`check --baseline` 在已有基準時不套用**(印一行 note),沒有基準時退回一般 gate、包含這條。`bug-report` 的設定摘要多一行。
  - **行為變化**:沒設 `failOnUnmatched` 的 exit code 不變;但有一部分未配對節點的 `reason` 會從 `ambiguous-or-missing-text`/`no-anchor`
    變成 `text-not-found`。依 reason 字串做事的下游要容忍新值(它本來就是開放集合)。預設設定下 `samples/demo` 的計數不變。
  - *New: `unmatched[].reason` gains `text-not-found` (the design text appears nowhere on the page Parity can see), and the optional
    `gate.failOnUnmatched` (e.g. `["text-not-found"]`, or `["*"]`) turns chosen unmatched reasons into a GATE FAIL (exit 1).
    Not applied by `check --baseline` while a baseline exists.*
- **新增:`compare.extras` 列出設計稿沒有的頁面元素**(minor;預設關閉,沒寫的設定檔行為不變)。配對以設計端為錨,
  頁面上多出一條 800×200 的橫幅原本不會有任何提示。`"compare": { "extras": "list" }` 會在 `check` 的輸出、`--md` 與
  `parity report` 的 Markdown 裡列出這類元素。**只列出,永遠不擋**:gate、exit code、分數、`summary` 計數、`--baseline`
  都不受影響;`check --reverse` 一律不算。匿名統計多送一個總數(見下一條)。
  - 列入條件:沒被配對、不是已配對元素的祖先、不在已配對的設計葉節點(或子節點全沒配到的已配對元素)裡面、看得見
    (有自己的文字、是 `img`/`svg`、或背景不是全透明)、落在視窗內的面積至少 64×64 px²。巢狀的只列最外層。
    門檻第一版固定、不開放設定。
  - 已知限制:擷取端沒有記錄邊框、陰影、`opacity` 與裁切——只靠邊框才看得見的元素不會被列出。
  - 設定(面 1):`compare.extras` 只收 `"none"`(預設)/`"list"`,不分大小寫;其他值(含 `"false"`、`null`)載入時 exit 2。
    bug-report 的設定摘要多一行。
  - `report.json`(面 4):每份報告新增 `extras`。沒開是 `null`,開了是 `{ total, items: [{ selector, tag, box }] }`
    (依面積由大到小、每頁最多 20 筆,`total` 是全部的數量;不帶元素文字)。舊報告讀成 `null`,既有欄位不變,
    Parity.Server 照常收件。本機報告 UI 與儀表板這一版還不顯示它。
  *New: `compare.extras: "list"` lists page elements the design has no node for. It only lists — the gate, exit code,
  score and summary are unchanged. Off by default; reports gain an `extras` key that is `null` when off.*
- **匿名統計多送兩個計數**(不動六面)。只有數字,圖層名、selector 一律不送;`--stats-preview` 看得到。收集站 2026-11-05 已先上線。
  - `data.unmatchedBy`:沒配對到的設計節點依原因計數,每次都送,全部配對到是 `{}`。這一版沒列出的原因算 `other`,原字串不送。
  - `data.extras`:`compare.extras` 找到的多餘元素總數,只有開了才送。沒有這個欄位代表沒開,跟 `0`(開了、沒有)不一樣。
  *Anonymous statistics gain two counts: `data.unmatchedBy` (unmatched design nodes per reason) and `data.extras` (how many extra
  elements `compare.extras` found, only when it is on). Numbers only, never layer names or selectors.*
- **文字配對放寬一層:只差空白或引號的文字配得上了**(量測語意,minor)。精確比對完全對不到時,才退回「忽略所有空白與看不見的格式字元、
  彎引號當直引號」再比一次,一樣要唯一才配。設計稿手動斷行的中文(`歡迎使用\n我們的服務`,頁面上是連著的)、直引號對彎引號、
  軟連字號原本都配不上,屬性一個都沒比到。
  - **行為變化**:這些節點現在會配上、會比屬性,所以配對率上升,原本看不到的落差會出現,硬落差可能讓既有專案轉紅(`--baseline` 也算新增)。
  - 同一段文字被行內元素拆開的(`歡迎使用<b>我們的</b>服務`、`請先<b>登入</b><br>帳號`)也配得上了,配到包住整段文字的最裡面那個元素。區塊容器不算:它的字體是別的元素的,配上去會比出假落差。
  *Text pairing now falls back to ignoring whitespace, invisible format characters and quote style when the exact text matches
  nothing, still only when exactly one element fits. Nodes that were unmatched may now pair and report gaps.*
- **新增:16 個比對項目,全部先做成軟落差**(minor)。會列出、不扣分、不擋、`--baseline` 不算新增;真實網站測過誤報之後,才逐項決定要不要改成硬落差。
  - **文字內容 `text`**:靠圖層名配上、文字卻不一樣的。忽略大小寫、空白、看不見的字元與引號樣式。手動對應的節點不比(設計系統常用佔位文字),
    快照基準不比(動態內容每次都不同)。新設定 `compare.text`:`soft`(預設)、`gate`(serious,會擋,快照基準也比)、`none`。
    **兩邊的文字會寫進 `report.json` 與 Markdown 報告,每段最多 120 字元**:報告送到哪裡,這些文字就到哪裡。不想要就設 `none`。
  - **子元件順序 `childOrder`、容器對齊 `mainAxisOffset`、`crossAxisOffset`**:自動排版容器原本完全看不到這些。順序比閱讀順序,會換行的容器在哪裡換行不一樣不算落差。受 `compare.position` 控制;視窗寬度與設計稿不同時不比。
    別的原因造成的位移不重複報(padding 或尺寸不一樣就跳過)。
  - **換行數 `lineCount`**:副標換行、下面全被推開時的根因。頁面量實際的行框。
  - **樣式**:`fontStyle`、`textDecoration`、`textTransform`、`textAlign`、`opacity`、`borderWidth`、`borderColor`、`shadow`、`shadowColor`、`gradient`。
    設計稿有寫才比:Figma 節點都有,手寫 JSON 寫了什麼比什麼。看不見的就不算:隱形的陰影(Tailwind 的元素預設就有)、透明的邊框(Carbon 的按鈕)、跟底色同色的邊框(Ant Design 的設計稿)、畫面上沒差別的大小寫轉換。漸層比種類、方向與頭尾色,`to top right` 這種要看框的比例才知道的方向不比。
  - **圖片內容 `image`**:新設定 `compare.images`,預設 `none`,`soft` 才比,每頁多拍一張整頁截圖。拿快照的參考截圖或 `designImage` 比,換壓縮格式或縮放不算落差。
    Figma 來源會匯出 frame 當參考圖:每個 frame 多打一次 API,存在 `.parity/cache`,`--refresh` 才重抓。沒有參考圖或匯出失敗只在 stderr 說一聲,不影響 check。
  - **面 4 `report.json`**:`diffs[].prop` 多這些值;`severity` 計數與 `nodesWithDiffs` 會變多(軟落差算 `minor`),分數與 gate 不變。
  - **面 6 快照**:新拍的快照多記這些樣式值,只記非預設值,信封多一個 `styleDefaultsOmitted`;實測大 5～18%。舊快照沒寫的是「不知道」,不比,不必重拍,要比就重拍一次。
  - **實測**:12 個非作者網站、18,540 個節點,頁面沒改時這些屬性幾乎不吵,`image` 例外,所以預設關閉。設計稿對實作的誤報率還沒量過(`docs/野生實查-2026-11-05-新比對項目.md`)。
  - **統計**:新屬性都在協定的封閉集裡,收集站 2026-11-05 已先上線。只送條數與區間,文字、圖層名、圖片雜湊一律不送。
  - Markdown 報告的期望值與實際值改用不會被反引號跳出的寫法:這裡的內容現在可能來自頁面,不能讓它在 PR 留言裡變成 Markdown。
  - Markdown 報告的開頭多一句未配對的數量:沒配對到的節點沒有比到任何屬性,分數看起來高也可能只是沒比到。
  *New soft gaps (reported, never gated, no score impact): `text` (`compare.text`), `childOrder`, `mainAxisOffset`, `crossAxisOffset`, `lineCount`,
  `fontStyle`, `textDecoration`, `textTransform`, `textAlign`, `opacity`, `borderWidth`, `borderColor`, `shadow`, `shadowColor`, `gradient`, and
  `image` (`compare.images`, off by default; with Figma it exports the frame once and caches it). Text gaps put up to 120 characters of both texts into
  `report.json` and the Markdown report. New snapshots store the non-default values (5–18% larger in testing); old ones simply do not compare them.*

## 2.2.0 — 2026-11-04

> **NuGet 通路改成每個平台一包,安裝指令不變。** `dotnet tool install -g Cornhsu.Parity` 現在只下載你這個平台的那一包,
> 約 44～54 MB,原本每個人每次都下載 244 MB(GitHub Action 每次執行都會重新下載,這裡省最多)。
> 從 2.1.0 `dotnet tool update` 上來照常,基準資料庫不用動。
> *The .NET tool now ships one package per platform, so you download about 44–54 MB instead of 244 MB. The install
> command and the requirements are unchanged.*

**升級必做 (upgrade required):升級後重跑一次 `parity install-browser`。** Microsoft.Playwright 從 1.63 升到 1.64,Chromium 換成
revision 1248。不重跑的話,`check` 等要開瀏覽器的指令會 exit 2(`Chromium is not installed yet`)。GitHub Action 每次都會自己裝,不用做。
*After upgrading, run `parity install-browser` once: Chromium moved to revision 1248. The GitHub Action does this for you.*

- **打包:一個指標包 `Cornhsu.Parity` + 九個平台包 `Cornhsu.Parity.<rid>`**(none;六面都沒動,所以是 minor)。
  單一套件到 2.1.0 已 244 MB,離 nuget.org 250 MB 上限只剩幾 MB,再長大就發不出新版。
  - 六個完整平台(win-x64、win-arm64、linux-x64、linux-arm64、osx-x64、osx-arm64),每包只帶自己平台的 Playwright Node 與
    SQLite 原生檔,43.9～53.5 MB。
  - `linux-musl-x64`、`linux-musl-arm64`(Alpine,各 4.2 MB)與 `any`(其他平台的後備,30.4 MB)不帶 Playwright:
    這些平台本來就跑不了要開瀏覽器的指令,留著它們是為了「現在裝得起來的人,改了之後都還裝得起來」。
  - 需求不變:.NET 10 SDK(最早的 10.0.100 實測可以,Ubuntu、Fedora、Alpine 自己打包的 SDK 也實測可以;.NET 8/9 SDK 跟以前一樣裝不起來)。
    不自帶 .NET runtime、不裁剪。
  - `action.yml` 與 npm 通路都不用改:Action 一樣是 `dotnet tool install`,npm 的 `dotnet publish` 檔案清單不變。
- **改善:沒有瀏覽器的平台,錯誤訊息看得懂了**(面 2 的 exit code 不變)。Alpine 與其他平台上,`check`、`snapshot`、`serve`、
  `map`、`baseline save` 一樣 exit 2、`install-browser` 一樣 exit 1,但訊息直接說這個平台不能開瀏覽器、哪些平台可以、
  哪些指令照常能用,不再是一條找不到的 node 路徑或「請先 build 你的專案」。
- **安全:ImageSharp 升到 3.2.0**(none;量測不變)。修掉 6 個已公布的漏洞(GHSA-j3p4-wp97-rph4、GHSA-j9gm-c75j-xc9q、
  GHSA-jjfr-hcj7-qf5w、GHSA-v76p-62qx-wwq2、GHSA-wmxv-xphr-5c9g、GHSA-gwg2-r3hj-4w44),`dotnet list package --vulnerable` 回到 0 個。
  Parity 只解碼 PNG/JPEG 並丟掉中繼資料,這幾個原本就碰不到,所以是降低風險,不是緊急修補。
  新舊兩版用 Parity 實際的解碼路徑解 518 張圖(18 張涵蓋各種格式的測試圖、500 張真實圖片),像素逐位元相同,`designImage` 的量測結果不變。
  3.2.0 起建置需要授權金鑰,repo 裡放了 Six Labors 核發的開源金鑰;**安裝與使用 Parity 不需要金鑰**,它只在建置時檢查,也不會進套件。
- **相依**:Microsoft.Playwright 1.63 → 1.64.1(Chromium revision 1243 → 1248、內附 Node 24.21 → 24.22,driver 的 Node 下限仍是 20),
  EF Core 與相關套件 10.0.12 → 10.0.14。`THIRD-PARTY-NOTICES.md` 同步。
  量測不變:2.1.0 與這一版對同一個真實網站(26 頁、6,911 個節點)和離線示範,報告除了路徑都相同。
- **文件:兩份 README 加「給 AI 助手」一段**(none):給替人安裝這個工具的 AI 助手看的匿名統計事實摘要。
- **CI**(none):`pack-smoke` 改成檢查每個包的內容(`scripts/verify-tool-packages.py`)並乾跑發版的推送順序;
  新增 `install-smoke`(六個平台各一台真機:用 Action 的方式裝、真的開瀏覽器跑 check、存讀基準)、
  `install-smoke-no-browser`(Alpine 與 any 後備包)、`install-min-sdk`。
- **發版流程**(none):`release.yml` 先推平台包、等 nuget.org 查得到、重新登入(臨時金鑰只活 1 小時)、最後才推指標包;
  中途失敗時指標包還沒上架,使用者照樣裝到上一版,重跑 job 即可。第一次發版的注意事項見 RELEASING.md。

## 2.1.0 — 2026-10-28

> **⚠ 這一版起,`parity check` 預設會送匿名使用統計(CI 也是)。** 只有計數與分數區間——不含網址、名稱、selector、
> 路徑、顏色或截圖,收集站不存 IP;用途是學術研究,只公開彙總後的結果。**關掉**任選一種:`DO_NOT_TRACK=1`、
> `PARITY_SHARE_STATS=false`(或與 XamlContrast 共用的 `CORNHSU_SHARE_STATS=false`)、設定檔
> `"stats": { "share": false }`、GitHub Action 的 `share-stats: false`。**先看會送什麼**:`parity check --stats-preview`
> (什麼都不送)。送的每一個欄位與理由見 README「Anonymous usage statistics」與 <https://stats.cornhsu.com/>。
> *Anonymous usage statistics are on by default from this release. Turn them off with `DO_NOT_TRACK=1`,
> `PARITY_SHARE_STATS=false`, `"stats": { "share": false }` or the Action's `share-stats: false`; see the README.*

- **新增:匿名使用統計**(面 1、2、3 都是加法,minor;協定是 stats-collector 的 `PROTOCOL.md`,與 XamlContrast 1.1 共用)。
  - **什麼時候送**:只有 `parity check` 跑出報告(exit 0/1/3)時送一次;`--reverse`、其他指令、exit 2 不送。
  - **送什麼**:工具版本(不含 commit)、作業系統、是否在 CI、選填的專案 ID,以及這次報告的分數、gate 結果(check 真正的
    exit code,含 `--baseline`)、頁數、設計來源類型(`figma`/`snapshot`/`file`/`image`)、設計節點與配對數、各嚴重度的
    落差數、各屬性的落差數/`missing` 數/`abs(delta)` 的區間分佈(長度以 px、顏色以 ΔE、字重以字重值分桶,左閉右開)。
    協定封閉集以外的屬性不送。
  - **開關**(第一個說不送的就不送):`DO_NOT_TRACK`(`0`/`false` 以外的值)→ `CORNHSU_SHARE_STATS`、`PARITY_SHARE_STATS`
    (`1`/`true`/`yes`/`on` 以外的任何值都算不送)→ 設定檔 `stats.share: false` → 從原始碼建出的版本(以 `0.0.0-` 開頭,例如 `0.0.0-dev`)永遠不送
    (設了 `CORNHSU_STATS_URL` 才送,給測試與本機驗證用)。
  - **告知只印 stderr**:本機第一次印一段說明並在 `<使用者設定目錄>/cornhsu/parity-stats-notice` 留標記,之後不再印;
    CI 上送成功時每次一行;不送的時候什麼都不印;stdout 一個字都不變。
  - **代價**:連線最多 1.5 秒、整體最多 3 秒,不重試、不跟隨轉址;送不出去就安靜略過,exit code、stdout、報告檔不變。
- **新增:`check --stats-preview`**(面 2 加法)。照常執行、什麼都不送,在 stderr 印出這次會送的完整 JSON(縮排)與
  會不會送、不送的原因;exit code、stdout、報告檔都不變。`check --help` 列出這個旗標與每一種關掉統計的方法。
- **新增:設定檔的 `stats` 區段**(面 1 加法;舊版靜默忽略)。`"stats": { "share": false }` 關掉統計;`"projectId"` 選填,
  16–64 個 `A-Za-z0-9_-` 字元,使用者自己隨機取(不會從 repo 推算);沒有 ID 的資料對應不到任何人,也就無法個別刪除。
  `share` 不是 `true`/`false`、`projectId` 格式不對、`"stats": null` 都是設定檔錯誤(exit 2),訊息指名欄位。
  區段裡拼錯的 key 與整份設定檔一樣靜默忽略——用 `--stats-preview` 確認開關有沒有生效。
- **新增:GitHub Action 的 `share-stats` input**(面 3 加法,預設 `'true'`,共 10 個 input)。`false` 時對 parity 設
  `PARITY_SHARE_STATS=false`;只收 `true`/`false`,其他值在安裝之前就讓 action 停下來(exit 2)。job summary 多一行:
  統計送了,或為什麼沒送。
- **文件:Parity 不再是「不連網」的工具**(none)。`parity bug-report` 的鐵則不變(它本身不連網、不自動送出任何資料),
  但它的用法文字原本寫「Parity makes no network connection」,改成「bug-report makes no network connection」;README、
  SECURITY.md、issue 範本同步。README 的「Security」列出 Parity 會連的三個地方。
- **CI:本 repo 自己的 workflow 不送統計**(none)。`ci.yml`、`release.yml` 整份設 `DO_NOT_TRACK: '1'`(release 用真版號
  建置後跑真的 check);測試行程另外預設 `DO_NOT_TRACK=1`、只准送往 loopback。
- **修正:`parity push` 在 GitHub Actions 的非 PR 事件上記得到分支**(push 屬實驗性;patch)。GitHub Actions 在
  PR 以外的事件把 `GITHUB_HEAD_REF` 設成有定義的空字串,Linux runner 上讀到的是 `""` 而不是「沒設」,原本的
  `--branch` → `GITHUB_HEAD_REF` → `GITHUB_REF_NAME` 停在空字串上:推 main 的 run 沒有分支,儀表板預設的 main
  視圖看不到它。現在空字串一律當沒設(`PARITY_SERVER`、`PARITY_TOKEN`、`GITHUB_*` 都是),空的 `PARITY_TOKEN`
  也改成「missing token」而不是送出去等 401。
- **新增:儀表板也收 XamlContrast 的報告**(未發佈的伺服器;`report.json` 與 `parity push` 的行為不變)。
  `POST /api/runs` 依 `X-Parity-Tool` 分流:沒帶 = `parity`(這一版之前的 `parity push` 都不送,照樣推得上來)、
  `xamlcontrast` = XamlContrast 1.x 的 `--json` 報告(schemaVersion 6;更新的回 422、0.x 的也回 422 並說要升級),
  其他值 400。XamlContrast 的 run 不算分數(`score` 是 `null`,不編一個),摘要計數另存一張表、逐筆 findings
  跟 parity 的落差一樣只留在 gzip 原文;新端點 `/api/contrast/overview`、`/api/contrast/trend`;`/api/runs` 與
  `/api/runs/{id}` 多一個 `tool` 欄位。parity 的總覽、趨勢與「跟上次比」只看 parity 的 run——同分支夾著一筆
  XamlContrast 的 run 時,「上一筆」原本會拿到它。既有資料庫第一次啟動時自動 migrate,既有的 run 一律標成 `parity`。
  推送端是 XamlContrast 的 `xamlcontrast --push`(那邊的實驗性功能)。
  XamlContrast 的 run 也有「跟上次比」(同專案、同分支的前一筆 XamlContrast run):`/api/runs/{id}/changes` 對它回
  新增、變差、修好、好轉的配對與沒變的組數,比法照 XamlContrast 自己的 `--baseline`——只看低於 AA 的、一組配對 =
  `file|element|fg|bg`(不含行號)、處數變多或最差比值低了超過 0.01 = 變差;多一格「好轉」(處數變少或比值變好,
  但還低於 AA)。兩筆的 XamlContrast 版本不同、或上一筆是 exit 3 時,畫面明講變化可能不是程式碼造成的。
- **新增:伺服器的部署前置(網頁外殼 M5)**(未發佈的伺服器)。
  - `Dockerfile`:映像裡只有伺服器、資料層與報告型別,沒有瀏覽器與引擎;資料庫與登入金鑰都在 `/data`;以非 root 執行。
    CI 新增 `docker-image` job:建映像、起容器、打 `/healthz` 與首頁、在容器裡跑 `create-project`,並確認映像裡沒有
    Playwright、引擎與 ImageSharp。
  - `Parity:PublicUrl`(環境變數 `Parity__PublicUrl`):邀請連結用它組。管理指令的 `create-invite` 原本硬寫
    `http://127.0.0.1:4322`,部署後發出去的連結是壞的;web 端的邀請原本照請求的 `Host`,反向代理後面可能是內部位址。
    寫錯(不是絕對的 http/https 網址)時伺服器起不來、管理指令 exit 2。
  - `Parity:KeysDirectory`:簽登入 cookie 的 Data Protection 金鑰放哪。沒設時 ASP.NET Core 放在家目錄,容器每重新部署
    一次就換一把、所有人被登出;映像裡預設 `/data/keys`。
  - 管理指令 `backup <file>`:SQLite `VACUUM INTO`,伺服器照常運作時寫出一致的副本;不覆蓋既有檔案、資料庫不存在時
    不會建一份空的。
  - 有設 `ASPNETCORE_HTTP_PORTS`/`ASPNETCORE_HTTPS_PORTS`(官方 .NET 容器映像預設帶 `ASPNETCORE_HTTP_PORTS=8080`)
    時不再被蓋回 `127.0.0.1:4322`——原本容器裡會聽在 loopback、外面連不進來,而且沒有錯誤訊息。
- **新增:儀表板的 XamlContrast 畫面**(未發佈的伺服器)。總覽多一列 XamlContrast 卡片(每個專案一張:fail · warn、
  方向、覆蓋率),點開是 fail/warn 兩條趨勢線;run 列表多一欄工具;XamlContrast 的 run 詳情是問題清單(檔案:行、
  元素、前景與底色的原文、深淺兩個主題的比值、門檻,原文是色碼或具名色時畫色塊)與無法解析的配對。趨勢圖的兩色
  跑過 validate_palette:紅配琥珀(`--sev-medium`)在 deutan 下 ΔE 5.0、正常視覺 12.3,兩項都不過;紅配 `#3e6fae` 六檢全過。

## 2.0.0 — 2026-10-23

**第一個 major。** 1.1.0 之後的產品稽核(2026-10-22)找到幾條「原本被接受、卻讓 gate 靜默失效或被靜默改讀」
的輸入,以及幾處量測與報告語意的缺口。照 1.x 的凍結規則只能先改成印警告;這一版直接改成正確的行為,下面「破壞性變更」
逐條附遷移方式。npm 通路的 Node 下限從 18 升到 20,依 npm 慣例也算破壞,一起放進這個 major。

**介面凍結延續到 2.x。** 1.0.0 節的六面凍結與演進條款,自本版起照樣適用於 2.x,以本版的形狀為準
(逐面現況見 `docs/公開介面盤點.md` 第 11 節)。六面是:`parity.config.json` schema(含容差預設值)、
CLI 與 exit code 契約(`0` 通過 / `1` 落差超 gate / `2` 執行錯誤 / `3` 配對可信度不足)、GitHub Action
inputs、`report.json`、baseline SQLite schema、`parity.snapshot.json`。演進條款:

1. 上述六面的介面破壞 → **major**(下一個是 3.0.0)
2. 量測語意演進(量得更準、配對規則變化,可能需重拍基準)→ **minor**,CHANGELOG 開頭顯著標示「升級必做」
3. 預設值調整(容差、gate 預設)→ **minor** + 顯著標示
4. 行為完全不變的修正 → **patch**
5. **minor 若需要重拍基準,工具必須大聲失敗並給指引**——不得靜默給錯誤結果

**例外:`parity push` 屬實驗性,不列入凍結。** push 子指令與伺服器協定屬實驗性,2.x 內可能在 minor 版本改變,
伺服器正式上線時再納入凍結。範圍:push 的旗標、環境變數(`PARITY_SERVER`、`PARITY_TOKEN`)與 exit code;
push 與 Parity.Server 之間的協定(`X-Parity-*` 標頭、HTTP 狀態碼、伺服器的拒收規則);push 寫進 job summary
的內容。伺服器還沒有公開部署(網頁外殼的 M5),現在就凍結的話,M5 想調整 push 的介面就得等到 3.0。
`report.json` 本身(含 `direction`)仍屬凍結面 4,不受這條例外影響。`parity push --help` 與主 help 標
`(experimental)`;執行時不印警告。新增的 `parity bug-report` 同樣屬實驗性、不列入凍結。

**GitHub Action 改用移動式 `@v2`**(跟隨最新 2.x;之後每個 2.x 發版把 `v2` 前移)。`v1` 停在 v1.1.0,不再前移。

**升級必做 (upgrade required)**——依序處理:

1. **Action 改引用 `@v2`**。`v1` 停在 v1.1.0,而 v1.1.0 的 `action.yml` 在 `version` 留空時安裝**不限 major**
   的最新版(限制 major 的修正在它之後才加)——沒填 `version` 的 `@v1` workflow 會用 1.1.0 的 action 步驟
   跑 2.x 的工具,下面的破壞性變更一條不少地照樣生效。**遷移:改成 `uses: HSU-YU-MING/cornhsu-parity@v2`**;
   暫時不想升的話,`@v1` 加上 `version: 1.1.0` 固定在 1.x。
2. **先確認 Node 版本,再重跑 `parity install-browser`**。Microsoft.Playwright 從 1.61 升到 1.63:Chromium
   換成 revision 1243,升級後不重跑 `parity install-browser`,`check` 等指令會 exit 2(`Chromium is not
   installed yet`)。**npm 通路(`npx cornhsu-parity`)另外需要 Node 20 以上**(破壞性變更第 8 條)——Node 18
   上連 `install-browser` 本身都會失敗,所以順序是**先升 Node、再裝瀏覽器**。
3. **用 `actions/download-artifact` 讀報告的下游 workflow,改讀 artifact 的根目錄**。artifact 名稱預設仍是
   `parity-report`,但裡面改成根目錄直接是 `report.json` 與 `parity-report.md`;1.1.0 的 artifact 內是
   `<repo>/<repo>/<working-directory>/.parity/report.json` 與 `_temp/parity-report.md`(上傳時以兩個檔的最近
   共同上層目錄為根)。**遷移:下載後改讀根目錄的 `report.json`**(例如
   `parity report --config … --in <下載目錄>/report.json`)。這不在凍結面內(面 3 凍結的是 inputs),但照舊
   路徑讀檔的步驟會靜靜讀不到檔,所以列在這裡。
4. **用 `--baseline` 的專案,升級後重存一次 baseline**(`parity baseline save`)。只給 `height` 的 target
   量測會變(破壞性變更第 4 條),重存之後才對齊。1.x 存的 baseline 裡的 font-family(soft)列不會造成誤報
   (第 2 條),比對結果把它們另計為 `ignored N`(baseline 的每一列都有去處:fixed + worsened + unchanged +
   ignored = 列數);重存 baseline 就不再有這些列。

**破壞性變更**——每條附遷移方式:

1. **`gate.failOn` 只收 `minor`、`medium`、`serious`、`critical`(不分大小寫),其他值載入時就 exit 2**
   (面 1)。1.x 用 Enum 解析:`none`、數字(`"9"`、`"4"`)、逗號字串(`"serious, critical"` 被讀成 7、
   `"serious, minor"` 被讀成 serious)、帶前後空白的值都能載入,不是讓 gate 靜默失效就是被讀成別的等級。
   **遷移:一個陣列元素放一個等級名**(`["serious", "critical"]`);1.x 寫 `none` 想關掉嚴重度 gate 的,
   改寫空陣列 `"failOn": []`——配對可信度的 gate(0 配對、`minMatchRate`)照常。錯誤訊息會指出是哪個值。
2. **soft 落差(font-family)不再擋 gate,`--baseline` 也不再把它算成新增**(gate 變寬:FAIL → PASS)。
   1.x 的 gate 沒排除 soft:`failOn` 含 `minor` 時,只有 font-family 落差的頁面分數 100/100 卻 GATE FAIL;
   `--baseline` 模式不看 `failOn`,調整 font stack 就多一條「新增」、exit 1。soft 落差照樣列在報告與 PR
   留言裡,只是不扣分、不擋。baseline schema 不變:新存的 baseline 不收 soft 列;1.x 存的舊 db 裡已有的
   font-family 列,只要那條落差還在就不算「修好」(比對時拿現況全部落差的鍵來比,含 soft),另計為 `ignored`,真的改對了才列為
   修好。**遷移:不用改設定;想清掉舊列就重存 baseline**(升級必做第 4 點)。依賴「字型堆疊一變就擋」的團隊,改在 review 時看報告的 soft 列——沒有替代的 gate 開關。
3. **`snapshot --width`/`--height` 與 `serve`/`map --port` 必須是正整數,否則 exit 2**(面 2)。**只收十進位
   數字,不收正負號與前後空白**:`375px`、`3.5`、`0`、`-800`,以及 1.x 接受的 `+375`、`" 375"`、`-0` 都是
   用法錯誤;`--port` 另外只收 1–65535(1.x 與這一版的第一稿要到 bind 時才失敗)。1.x 遇到非整數靜默退回
   預設值(`--width 375px` 會以 1280 寬凍結手機基準),0 與負數原樣交給瀏覽器。現在在讀設定檔、開瀏覽器之前就以
   用法錯誤結束(`--width expects a positive integer (got "375px")`、
   `--port expects an integer from 1 to 65535 (got "65536")`)。**遷移:只寫數字**(`--width 375`,不加單位、
   正號或空白)。
4. **target 只給 `height`(沒給 `width`)時,`check`/`serve`/`map`/`baseline save` 照用它**(演進條款 ②
   的量測語意變化)。1.x 在寬度沒給時把寬高一起換成設計 frame 的尺寸,`height` 被靜靜丟掉(`snapshot` 則
   照用,兩邊量的視窗不一樣高)。現在兩個欄位各管各的軸:寬用 frame 的、高用給的。
   **遷移:想維持 1.x 的量法就拿掉 `height`;留著的話,用 `--baseline` 的專案重存 baseline**(升級必做第 4 點)。
5. **`report.json` 頂層多一個 `direction` 欄位;`check --reverse` 的報告不再被當成一般報告**(面 4)。
   值是封閉集 `forward`/`reverse`,一律寫出;沒有這個欄位的舊檔讀成 `forward`,`schemaVersion` 維持 1。
   讀端只收這兩個**小寫字串**:大小寫不同(`"Reverse"`)、其他字串、數字、`null` 一律拒收——`parity report`
   與 `push` exit 2(訊息 `"direction" must be "forward" or "reverse" (got …)`),Parity.Server 回壞資料,
   儀表板也照同一套規則讀。
   1.x 的 reverse 報告期望/實際已對調,信封卻沒有任何標記:`parity report` 照正向重算 gate、顯示 GATE FAIL,
   `parity push` 把它當一般 run 推上儀表板。現在 `parity report` 對 reverse 報告不做 gate(照
   `check --reverse` 的樣子標明),`parity push` 在本機拒推(exit 2),Parity.Server 也拒收。
   **遷移:拒收未知欄位的嚴格解析器要接受 `direction`;不要 push `check --reverse` 的報告**(它本來就不是
   gate 用的)。
6. **`parity report` 讀到比自己新的 `schemaVersion` 時 exit 2**(面 2、面 4)。1.x 照讀,新版加的欄位被靜靜
   丟掉、Markdown 可能不完整。現在與 snapshot 讀端、`parity push`、Parity.Server 一致:比自己新就拒收。
   **遷移:用寫出那份報告的 Parity 版本(或更新的版本)來 render**。
7. **`designImage` 只接受 PNG 與 JPEG,其他格式 exit 2**(面 1 的有效值)。文件一直寫 PNG/JPG,但 1.x 實際
   會解 ImageSharp 支援的所有格式(WebP、BMP、GIF、TIFF…)。判格式看檔案內容,不看副檔名;錯誤訊息一律帶檔案路徑,並分清楚是空檔、損毀的 PNG/JPEG、認得的其他格式(說出是哪一種),還是根本不是圖。收窄之後,
   ImageSharp 3.1.12 的 BigTIFF 解碼 DoS(GHSA-wmxv-xphr-5c9g,3.1 線沒有修補版)碰不到。
   **遷移:把設計圖轉成 PNG**。
8. **npm 通路需要 Node 20 以上**(主套件 `engines.node` 從 `>=18` 改成 `>=20`)。npm 版讓 Playwright driver
   用你自己的 Node 跑,而 1.63 的 driver 下限是 20。NuGet 通路(`dotnet tool`)與 GitHub Action 不受影響。
   **遷移:升到 Node 20+,再跑 `parity install-browser`**(升級必做第 2 點)。

**新增**

- **新增:Action 的 `artifact-name` input**(面 3 的加法)。預設 `parity-report`,與 1.x 相同。matrix 或同一次
  執行呼叫多次時,每次給不同的名稱(例如 `parity-report-${{ matrix.site }}`):每個名稱各自一個 artifact、
  各自一則 PR 留言(留言開頭的標記是 `<!-- parity-report:<名稱> -->`;預設名稱沿用 `<!-- parity-report -->`,
  升級後照樣更新 PR 上原本那則)。1.x 第二次上傳撞名 409,留言也互相覆蓋。只收英數字與 `.` `_` `-`
  (1–100 字,不可以 `-` 開頭、不可以全是點,例如 `.`、`..`、`-rf`),其他值 exit 2。同一個 job 呼叫兩次時,check 步驟會先清掉前一次留在 `$RUNNER_TEMP` 的報告,
  check 沒跑就不上傳。多次呼叫優先用 matrix:同一個 job 裡第一次呼叫的 gate 失敗,job 就停在那裡,第二次不會跑。

- **新增:`parity bug-report`**(**實驗性**,不列入凍結)。在本機整理回報 bug 需要的資訊並印出來:Parity 版本(含
  commit)、作業系統與架構、.NET、Playwright driver 實際用的 Node、Playwright 版本、Chromium 預期的 revision 與是否
  已安裝、安裝通路;給 `--config` 時再加設定檔的**結構摘要**(targets 數、網址種類、設計來源類型、tolerances、
  failOn、minMatchRate、compare)。**絕對不收**網址、route、selector、節點名稱、文字、Figma fileKey、token、檔案路徑
  (一律遮成 `<path>`)、環境變數的內容——摘要只讀白名單欄位;外部來源的自由文字也只收白名單形狀(Node 的輸出只收
  `v20.11.1` 這種版本字串、Chromium 目錄只收數字 revision,其他印 `unrecognized`);整份文字最後再過一次遮罩
  (網址含沒有 scheme 的、email、Windows/UNC/Unix/`~` 路徑含有空白的,以及任何帶斜線的字)。最後印一個預填好的
  GitHub issue 網址(錯誤回報範本);太長時網址只帶摘要欄位,提示把全文貼上。**Parity 本身不連網**,預設只印網址;要說準確:遮罩過的報告全文在網址的
  query string 裡,打開網址(自己點,或 `--open` 交給瀏覽器)時就會送到 github.com、也會留在瀏覽器紀錄,issue 要使用者
  自己按送出才會建立。
- **新增:報告裡的回報連結**(none:Markdown 與本機 UI 不屬於凍結面)。`check --md`、`parity report` 的 Markdown 與
  Action 的 PR 留言最後一行是「Report a misjudgment」,連到誤判/漏判範本的預填網址(`issues/new?template=1-misjudgment.yml`),
  並提醒貼報告片段前先遮掉內部網址與內容;`parity serve` 的本機報告 UI 頂列也有同一個連結。只是連結:工具不連網、
  不送任何資料。不進 report.json。
- **新增:GitHub issue 範本**(none:只動 repo 設定)。三張表單——誤判/漏判(設計值、實作值、哪個屬性、為什麼認為判斷錯了;
  附截圖或報告片段前提醒先遮掉網址與內容)、錯誤回報(版本、安裝通路、作業系統、Node、Chromium、重現步驟、預期與實際)、
  功能建議;`config.yml` 關掉空白 issue,安全問題導向私下回報與 SECURITY.md。

**產品 bug 修正(2026-10-22 稽核)**——每條標出它單獨來看的 semver 判讀。會讓原本接受的輸入變成錯誤、
或改變量測/gate 結果的修法,列在上面的「破壞性變更」。

- **修正:`parity serve`/`parity map` 等伺服器真的在監聽才印網址、開瀏覽器**(patch)。以前在啟動 Kestrel
  之前就印 `report UI:` 並開瀏覽器,慢一點的機器上瀏覽器會先吃到 connection refused;埠被占用時也會先印出
  一個連不上的網址才失敗。現在先啟動、再印網址,埠被占用時在印網址之前就以 exit 2 結束。
- **修正:npm 啟動腳本認得 win32-arm64 與 linux-arm64**(patch)。這兩個平台包 1.1.0 就有發佈,
  但啟動腳本的平台表只有 4 筆,`npx cornhsu-parity` 在這兩個平台印「沒有預先建置版本」並 exit 1。
  新增測試要求啟動腳本的平台表與 `npm/prepare.mjs` 一一對應。
- **修正:Action 的 artifact 不再漏掉 report.json**(patch)。`check` 把報告寫在設定檔所在目錄的
  `.parity/`,Action 卻固定上傳 `<working-directory>/.parity/report.json`——`config` 指向子目錄時,
  artifact 靜靜只剩 Markdown。現在 check 步驟跑完後把設定檔目錄的 report.json 與 Markdown 複製到
  `$RUNNER_TEMP/parity-artifact/`,上傳那個固定目錄;報告本身的位置不變(之後的步驟照舊找得到)。
  artifact 名稱(預設值)不變,**內部路徑改變**(見開頭「升級必做 (upgrade required)」第 3 點的遷移方式)。上傳路徑刻意不經
  step output:input 值帶換行時會被寫成新的 output 行(可改寫 exit、指定上傳任意檔),這一步寫進
  `$GITHUB_OUTPUT` 的只有數字 exit code。複製時只收一般檔案、不跟 symlink——這是新的複製這一步本身要防的事:
  若單純用 cp,repo commit 一個 `.parity/report.json` → `/proc/self/environ` 之類的 symlink,就會把這一步的環境
  (含 `FIGMA_TOKEN`)複製進 artifact。1.1.0 沒有這一步(它直接上傳 `<working-directory>/.parity/report.json`),
  所以這條不是對已發佈版的安全修正。
- **修正:Action 只安裝自己那個 major 的工具**(patch)。`version` 留空時,v1.1.0 的 action 執行不帶範圍的
  `dotnet tool install`,裝的是最新穩定版,不管引用的是哪個 `@v`。現在用浮動版號 `"2.*"`(取最高的 2.x
  穩定版;NuGet 的區間寫法 `[2.0.0,3.0.0)` 會取**最低**版,不能用),`@v2` 只會裝到 2.x,3.0.0 發佈時也不會跨過去。
  `v1` 停在 v1.1.0,沒有這個修正——見開頭「升級必做」第 1 點。
- **修正:Parity.Server 不再間接帶著 Playwright**(未發佈的伺服器;CLI 行為與 wire 格式不變)。
  `Parity.Server.Data` 原本引用 `Parity.Engine`,把 Microsoft.Playwright 與整個 node driver(約 103 MB)
  帶進伺服器的建置產物——鐵則「雲端不跑瀏覽器」只靠測試掃型別參考把關,反射載入擋不住。現在報告契約
  (report.json 型別、`ReportWire`、`FidelityScore`、`DiffRecord`/`BaselineComparer`、`Box`)拆到零套件
  相依的新組件 `Parity.Report`(命名空間不變),伺服器與 `Parity.Storage` 只引用它;伺服器的 publish
  產物裡不再有 Playwright、ImageSharp 或引擎組件。新增測試沿伺服器的 ProjectReference 走完整張圖檢查。
  NuGet tool 包多一個 `Parity.Report.dll`,其餘不變。
- **修正:`parity push` 的 job summary 圖示跟著儀表板的最終判定**(未發佈的 push)。沒給 `--gate-exit`、
  又找不到 config 時,CLI 不知道 gate 結果,伺服器改用預設口徑(critical/serious)判定並在回應帶
  `gateFailed`;summary 原本只看 CLI 自己的結果,一律顯示 ✅——正是 M4.5 要根治的「CI 綠、儀表板紅」。
  現在用回應的 `gateFailed`;兩邊都不知道時不放圖示。
- **修正:`parity lint --target` 指到不存在的 route 時,錯誤訊息改成 `no target with route …`**
  (patch:exit 2 不變,只改訊息)。原本說 `the config file declares no targets.`,但 config 明明有 target;
  現在與 `check` 同一句。
- **修正:設定檔區段寫成 `null` 時,錯誤訊息指名是哪個欄位**(patch:exit 2 與報錯時機都不變)。
  `"gate": null`、`"compare": null`、`"gate": { "failOn": null }` 載入時、`"targets": null`、
  `"tolerances": null`、`"targets": [null]` 用到時,原本都只印 `Object reference not set to an instance
  of an object.`;現在印 `config <路徑>: "targets" is null — it must be an array of targets …`。
  不碰這些區段的指令(`report`、`push`、`baseline list`)行為不變。
- **修正:用法文字與解析器同步**(patch:只改 help 文字,解析器接受的旗標不變)。`push` 的用法補上
  `--token`(註明僅供本機試用)並更正 branch 的來源(先 `GITHUB_HEAD_REF`、再 `GITHUB_REF_NAME`);
  `baseline save` 的用法補上 `--target`、`--headed`;`map` 的用法補上 `--watch`、`--open`。新增測試要求
  每個指令 `--help`(與主 help)列出的旗標集合等於該指令解析器的 spec。
- **修正:儀表板的 Figma 深連結真的會出現**(未發佈的網頁外殼;M4.5 #5 原本完全失效)。引擎寫的
  `designReference` 是 `<fileKey>#<frame>`,前端卻拿整串比對 `^[A-Za-z0-9]{15,}$`,裡面有 `#` 所以永遠
  不成立。現在先取 `#` 之前的部分再驗證,node-id 照 CLI 的 Markdown 報告把 `:` 換成 `-`。解析抽成
  `web/src/figma.ts`,用 Node 內建 test runner 測(`npm test`,CI 的 web-build job 也跑;需要 Node 22.6+ 的
  型別剝除,`web/package.json` 已宣告 `engines`)。
- **修正:比自己新的報告 `schemaVersion`,`push` 在本機就擋**(未發佈的 push)。本機信封檢查原本只驗
  `reports` 欄位,`schemaVersion: 99` 一路送到伺服器才被 422 擋下;現在本機就 exit 2、不送出。
  `parity report` 同樣改成拒收(破壞性變更第 6 條)。
- **修正:同時設了 `figmaFileKey` 與 `designFile` 時,不再產生壞掉的 Figma 連結**(patch:只影響 Markdown
  與本機報告 UI 的連結)。`designFile` 優先於 `figmaFileKey`,設計來源其實是本機檔(snapshot 的 designId
  是 CSS selector),Markdown 與 `parity serve` 卻拿 `figmaFileKey` 組出點了就壞的 figma.com 連結——
  `init` 範本預設就有 `figmaFileKey`,改走 snapshot 時沒刪掉就會遇到。現在只有設計來源真的是 Figma 才連。
- **修正:`parity report` 重生的 Markdown 也把圖層名連回 Figma**(patch:只改 Markdown 內容)。
  `check --md` 一直有這些連結,`report` 呼叫 `MarkdownReport.Render` 時卻沒傳 `figmaFileKey`。
  套用上一條的條件(有 `designFile` 就不連)。
- **修正:`parity push` 推超過 20 MB 的報告時,穩定拿到 413 的提示**(未發佈的 push)。Kestrel 依
  Content-Length 回 413 後在上傳途中關連線,客戶端常常只拿到 `An error occurred while sending the
  request.`。現在超過 1 MB 的報告送 `Expect: 100-continue`,伺服器先回 413/401、本文不送出;exit 2 不變。
  代價與保險:中間的 proxy 若既不回 100 也不回最終狀態,大報告每次最多多等 15 秒才開始送本文;
  若它回 417 Expectation Failed,拿掉 Expect 重送一次(加 Expect 之前同樣的推送會成功,不能因此變 exit 2)。
  每次送出各有 60 秒逾時,所以重送時整個 push 最多約 2 分鐘。`parity push --help` 寫明了這些。
- **修正:npm 啟動腳本自己的錯誤改回 exit 2,訊息改成英文**(patch:修回 exit code 契約)。平台不支援、
  找不到平台包、執行檔起不來,原本都 exit 1——在 CLI 契約裡 1 是「落差超過 gate」,CI 會把「工具沒裝好」
  讀成「設計還原度不合格」。訊息原本是中文(CLI 本體 0.12.0 起全英文)。
- **修正:`parity snapshot --out` 可以指到還不存在的目錄**(patch)。原本寫截圖與 JSON 前不建目錄,
  瀏覽器擷取全部做完之後才 exit 2(`Could not find a part of the path …`);`check --out` 一直會先建。
- **修正:Parity.Server 的 web host 與管理指令開同一個資料庫**(未發佈的伺服器)。原本管理指令只讀
  `PARITY_SERVER_DB`、web host 只讀 `ConnectionStrings:parity`:只設前者時 `create-project` 寫進一個檔、
  web host 開的是 ContentRoot 下的另一個,push 回 401、邀請連結回 404。現在兩邊共用同一個解析:
  `ConnectionStrings:parity` → `PARITY_SERVER_DB` → `parity-server.db`(cwd/ContentRoot)。
- **修正:登入端點不再透露帳號存不存在,鎖定也繞不過**(未發佈的伺服器)。找到的探測管道:(1) 不存在的 email
  直接回 401、不跑 PBKDF2,回得明顯比存在的帳號快;(2) 只有存在的帳號連錯 5 次會看到 `too many failed attempts`;
  (3) 鎖定中的帳號 Identity 不驗密碼、3–7 ms 就回(其他 401 約 80–90 ms);(4) 並發:同一個 email 同時送 40 次
  錯誤密碼,真帳號 40 次都回 incorrect、計數只加到 2(EF 的 ConcurrencyStamp 衝突讓 Identity 不計數),鎖定被繞過,
  不存在的 email 卻是 4 次 incorrect、36 次鎖定;(5) 這一版的第一稿把不存在 email 的計數放在記憶體、上限 10,000
  筆、滿了就清空,灌 10,001 個假 email(64 秒)就洗掉;(6) 真帳號打錯密碼多一次 db 寫入,穩定慢 1.4–2 ms。現在:
  - 存在與不存在的 email 走同一條路:失敗次數與鎖定記在 db 的 `LoginThrottles` 表(以正規化 email 為鍵,新
    migration),兩邊都是查使用者、查這一列、驗一次密碼、寫這一列;鎖定中也驗一次、不寫。語意照 Identity:
    第 5 次失敗鎖 5 分鐘(`IdentityOptions.Lockout`)、鎖上時計數歸零、鎖定中不累計、成功登入清掉。真帳號不再用
    Identity 的 AccessFailedCount/LockoutEnd——升級時的 migration 把它們的現況(計數 > 0、或鎖定還沒到期)搬進新表,
    被鎖的人不會一升級就解鎖。沒有容量上限,也就沒有淘汰。
  - 同一個正規化 email 的登入在伺服器內一次只跑一個,並發下計數正確。
  - 接受邀請也走同一套:既有帳號被重邀時要驗密碼,這個入口與登入共用額度、序列化與失敗計數(錯 5 次就鎖,
    鎖定中登入與接受邀請都擋)。
  - 登入額度:每個用戶端 IP(IPv6 以 /64 為一個,IPv4-mapped 位址當成 IPv4)每分鐘 20 次、每個 email 每分鐘 10 次(一分鐘滑動視窗;設定
    `Parity:Login:PerIpPerMinute`、`Parity:Login:PerEmailPerMinute`;設錯——0、負數、不是整數——伺服器啟動時就失敗並點名設定鍵),超過回 429 + `Retry-After`,在任何查詢
    與密碼驗證之前擋下,存在與否一視同仁。
  - 實測(審查者的腳本,真伺服器):額度放寬時,6 組真帳號與 6 組不存在 email 的 40 次並發都是 4 次 incorrect、
    36 次鎖定;預設額度下,40 次並發只有 10 次進到驗證(4 incorrect、6 鎖定、30 次 429)。灌 10,001 個假 email:
    預設額度下 2.6 秒內全部 429;額度放寬時灌完(77 秒)先前的鎖定都還在(表裡 10,299 列)。時序(額度放寬):
    審查者的分類器(每個新帳號 5 次失敗的平均)判對 28/60,等於用猜的(原本 47/60)。
  - **還剩下的**:時序差沒有歸零。同一個 email 反覆失敗的節奏下,不存在的 email 中位數反而慢 0–1.5 ms(6 次量測
    有 5 次是它較慢,原因未定位;量測時機器上同時有其他建置在跑),攻擊者照「新帳號試 5 次」量則分不出來;
    節流列存在與否(UPDATE 或 INSERT)也會影響時間,而真使用者自己打錯密碼又沒再登入成功會留下一列。序列化只在
    單一行程內有效,多個伺服器實例共用一個 db 時要改成 db 層的鎖;IP 額度擋不住分散在很多 IP 的攻擊(email
    額度與 5 次鎖定照常有效);**部署在反向代理後面時,預設設定會讓任何一個人把所有人擋在登入外面**:伺服器看到的來源都是代理的位址,
    `X-Forwarded-For` 不算數,有人用亂數 email 每分鐘打 20 次,所有人(包括密碼正確的人)都 429(驗證者實測)。
    零改碼的開關:環境變數 `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`,ASP.NET Core 就採信 `X-Forwarded-For`、
    每個真正的用戶端各算各的額度——**只能在信任的代理後面開**(代理要覆寫而不是附加這個標頭),否則任何人都能
    偽造來源 IP、繞過 IP 額度;
    鎖定與 email 額度可以被拿來讓特定使用者暫時登不進去(鎖定機制本來的代價);`LoginThrottles` 每個嘗試過的
    email 一列、不清理(實測 10,330 列約 1 MB),成長速度受 IP 額度限制。範圍只到登入端點。
- **修正:`tokensFile` 讀不到或寫壞時說清楚是哪裡,並允許註解**(patch)。原本 `catch { return null; }`
  把檔案不存在、JSON 壞掉、值是數字、有 `//` 註解全當成「沒有 token」:`lint` 接著報
  `lint requires design tokens: set tokensFile in the config`——叫人去設一個已經設了的欄位;`check --md`
  與 `report` 則靜靜少掉 token 提示。現在 `lint` 分別報 `tokensFile not found`、`is not valid JSON`(附行號)、
  `"x" is a number, but token values must be strings`、`defines no tokens`(exit 2 不變);`check --md` /
  `report` 照常出報告、在 stderr 警告。tokens 檔與 `parity.config.json`、`parity.map.json` 一樣允許 `//`
  註解與尾逗號(原本會被當成「沒有 token」的檔現在讀得到)。
- **修正:`baseline list` 與 `check --baseline` 在 db 不存在時不再建出空的 db**(patch:exit code 與輸出不變)。
  唯讀的查詢會留下一個 32 KB 的空 `parity.baseline.db`;被順手 commit 之後,CI 的 `--baseline` 就一直走
  「no baseline yet」、退回一般 gate。現在只有 `baseline save` 會建檔。
- **修正:Action 的 `config`/`target`/`version` 帶換行時直接拒跑**(patch:原本這種值本來就跑不起來)。parity 會把
  config 與 target 原樣印到 stderr,值裡的換行讓後面的內容落在行首,成了 runner 會解析的 workflow command
  (`::add-mask::`、`::set-output`…)。現在 check 步驟在呼叫 parity 之前就檢查換行(LF 或 CR),有就記為
  exit 2(執行錯誤)、不呼叫 parity,錯誤訊息也不印出 input 本身。`version` 同理(`dotnet tool install` 的錯誤訊息
  會把版本原樣印出):Install 步驟遇到換行直接失敗、不呼叫 dotnet——帶換行的版本本來就裝不起來。
- **修正:Action 找舊的報告留言時看完所有分頁**(patch)。原本只看第一頁(30 則),PR 留言一多、Parity 的
  留言落到後面的頁時,每次都找不到標記、每次都貼一則新的——與「同一則原地更新、不洗版」相反。
- **修正:Action 只更新 `github-actions[bot]` 自己的報告留言**(patch)。原本取「最舊的、以 marker 開頭」的留言、
  不看作者:任何人搶先貼一則以 marker 開頭的留言,bot 就會去改那則——`GITHUB_TOKEN` 改不了別人的留言(403),
  報告就永遠貼不上。
- **修正:主控台輸出裡來自 repo 內容的字串,控制字元跳脫成字面**(patch:console 輸出不屬於凍結面)。
  設計稿的圖層名、selector、設計值、設定檔的 route 帶換行時,原樣印出會讓後面的內容落在行首——在 GitHub
  Actions 裡就成了 runner 會解析的 workflow command(`::warning …`)。check、lint、snapshot、baseline 的一般輸出
  與警告改成把換行印成 `\n`(其他控制字元印成 `\uXXXX`)。gate 與報告不受影響;例外訊息尚未處理(ROADMAP)。
- **CI:離線示範除了 exit 1,也斷言報告計數**(none:只動 CI)。比照 XamlContrast 的 `jq -e` 形狀,
  驗 12 個設計節點配到 11、3 個節點有落差(5 serious + 1 條 soft 的 minor)——「工具真的會擋」與
  「擋的數量沒有莫名其妙變動」一起驗。數字以沒有 `parity.map.json` 的 checkout 為準;新增的真瀏覽器
  測試對 demo 的乾淨複本實跑、拿 ci.yml 裡的數字比對。
- **相依:網頁外殼(`web/`)的 vite 6.4.3 → 6.4.5**(none:dev 相依,不進 NuGet/npm 套件,建置產物逐位元相同)。
  `npm audit` 的 1 個 high 歸零:vite 開發伺服器的 GHSA-9jrq-w75r-8gcw(自訂 middleware 的跨來源腳本執行)、
  GHSA-rq7h-c2jc-7f22(`server.fs.allow` 之外的檔案),以及它內含的 launch-editor 的 GHSA-698v-4r3x-3vcv、
  GHSA-r825-w8mm-5pxw、GHSA-587h-7wmj-h5pm。都只影響本機 `npm run dev`;正式相依(`--omit=dev`)本來就是 0。
- **打包:NuGet 與 npm 套件附上第三方授權聲明**(none:行為不變)。新增 `THIRD-PARTY-NOTICES.md`(各通路夾帶的
  第三方元件與授權),放在 NuGet 套件根目錄與每個 npm 平台套件裡;npm 的平台套件與主套件也補上 `LICENSE`。
  另外 tool 套件不再夾帶沒有用到的 `System.IO.Hashing.dll`(SourceLink 的傳遞相依帶進來的)。
- **安全:設計圖解碼不再讀中繼資料,關閉 ICC 解析路徑**(patch:像素不變)。`designImage` 解碼時不讀 ICC／EXIF／
  XMP／IPTC(取樣只用像素),解碼後也不留 ICC 設定檔。ImageSharp 3.1.12 的 ICC CLUT 記憶體配置(GHSA-gwg2-r3hj-4w44,
  3.1 線沒有修補版)要讀設定檔內容才會觸發:Parity 原本就不讀,現在設計圖上也沒有可讀的。改動前後解碼出的像素
  逐位元相同(測試以帶 ICC、EXIF、Adobe APP14、tRNS 的 PNG/JPEG 鎖住)。
- **安全:Action 與 CI 呼叫的 `actions/*` 改釘 commit SHA**(patch:行為不變)。`action.yml` 的 `setup-dotnet`、
  `upload-artifact`,以及 ci.yml／release.yml 的 `checkout`、`setup-dotnet`、`setup-node`、`upload-artifact` 原本跟著
  移動式 tag(`@v7` 等):上游的 tag 一被改指,跑的就是別的程式碼——action.yml 跑在使用者的 runner 上。現在釘
  40 碼 SHA,行尾註解標版本(`# v7.0.1`);`NuGet/login` 原本就有釘。新增測試要求這三個檔的每個 `uses:` 都是 commit SHA。

**網頁外殼動工(M1:報告進得來)**——引擎/外殼分離的第二家外殼:一個只收報告、
只給人看的團隊儀表板。**鐵則:雲端不跑瀏覽器**——伺服器唯一收掃描結果的入口只收「已完成的報告」
(其他寫入端點只管登入、邀請、成員、token 與刪除 run),不存在任何「給我 URL 我去掃」的入口;
掃描永遠發生在本機/CI。

- **新增:`parity push` 子指令**(**實驗性**,不列入凍結——見開頭的例外;伺服器尚未公開部署)。把既有的 report.json 送上
  Parity.Server:token 走 `PARITY_TOKEN` 環境變數(CI secret;`--token` 旗標僅供本機
  試用,旗標值會進 shell 歷史與 CI log)、`--server` 或 `PARITY_SERVER`;
  commit/branch 自動吃 GitHub Actions 環境(`GITHUB_SHA`;branch 先取 PR 事件的 `GITHUB_HEAD_REF`,
  沒有才用 `GITHUB_REF_NAME`)。
  送出前在本機先驗報告信封,壞檔案不浪費往返。
- **新增:網頁外殼 M4.6——防禦層(拋開部署視角後的純軟體盤點)**。
  1. **端點層整合測試進 CI**:M3 當時用 curl 手跑的認證劇本(401/403/邀請單次/
     唯一 Owner 防呆/token 換發/登出回 401…)翻譯成 WebApplicationFactory 整合測試——
     cookie 設定與 RequireAuthorization 接線從此有防回歸護欄,不再只活在對話紀錄裡。
  2. **誤推的 run 可刪除**(Owner 限定):資料出錯要有後悔藥,否則一次誤推永久污染趨勢。
  3. **unmatched 升格為正式區塊**:「畫了但沒做出來」是落差的第三類,對 PM 很可能是
     漏做的功能——可展開清單(圖層/原因/尺寸)、點列在藍圖亮框;渲染上限 100 並誠實
     聲明餘量(野生驗收:Codex 總表 406 個 unmatched)。
  4. **稽核紀錄**:邀請/成員異動/token 換發/刪 run 全部留帳(who/when/what,
     actor email 快照、只增不改),Owner 在設定頁可查——規畫書自己開的支票兌現。
  5. **藍圖縮放/平移**:滾輪縮放、拖曳平移、雙擊復位——大頁面(實測 333 節點)的
     「在哪裡」不再點不到。
- **新增:網頁外殼 M4.5——工作流的結締組織(產品視角盤點出的六件必補)**。
  骨架(收報告/看落差/趨勢/帳號)之間的接線:
  1. **分支語意**:總覽與趨勢預設看 main/master、分支可篩——PR 分支的 push 不再污染
     主線的分數與趨勢(污染案例有測試釘住)。
  2. **gate 口徑統一**:`parity push` 把 CLI 的真實 gate 結果帶上去(依 config 的 failOn
     重算;CI 可用 `--gate-exit` 傳 check 的原始 exit code,含 --baseline 語意),伺服器
     不再自行重判——「CI 綠燈、儀表板紅字」的口徑分裂根治。
  3. **「跟上次比變了什麼」**:run 詳情頁頂部的變更摘要條(🔴 新增 / 🟠 惡化 / 🟢 修好 /
     不變),比對同專案**同分支**的前一筆,語意直接用引擎的 BaselineComparer(與 CI 的
     baseline 模式同一套身分鍵),不另發明。
  4. **PR ↔ 儀表板接通**:push 在 GitHub Actions 內自動把儀表板連結寫進 job summary;
     run 的 commit 連回 GitHub(repo 網址由 CI 環境自動帶)。
  5. **Figma 深連結**:落差節點可一鍵跳回 Figma 圖層(與 CLI Markdown 報告同能力)。
  6. **`/healthz`**:uptime 監測要 ping 的是「資料庫活著」,不是「首頁回 200」。
- **新增:網頁外殼 M3——帳號、角色與邀請制(讀取端點自此一律要登入)**。
  認證裁決:email+密碼(ASP.NET Core Identity,只用使用者半邊、無 AspNetRoles)——
  magic link 需要寄信基礎設施,v1 沒有;邀請連結即身分驗證,無開放註冊、不寄信。
  - 角色 = 專案級成員資格(owner/member/viewer;**Project 即租戶**,組織層已裁):
    讀取全部走成員過濾(非成員連指名專案也拿不到);管理端點(成員/邀請/CI token 換發)
    Owner 限定;**唯一 Owner 不可自移**。
  - 邀請:連結 7 天過期、單次使用、token 只存 SHA-256、重邀同人覆寫角色;
    bootstrap 走 `create-invite` 指令。CI token 可換發(舊 token 立即失效)。
  - 密碼政策:長度重於字元雜技(10+ 字元);內建 lockout 節流;cookie SameSite=Strict。
  - 前端:登入/接受邀請/專案設定(成員、發邀請連結、token 換發——秘密都只顯示一次)。
  - M1 期間的「非 localhost 拒啟」保險絲**已隨本次拆除**。它是「讀取端點還沒有認證、
    唯一防線只有『只聽本機』」那段期間的權宜:綁對外位址就拒絕啟動,另附一個自擔風險的
    明示逃生口。現在讀取有認證了,保險絲與逃生口一併移除,程式碼裡不再有任何繞道開關
    ——**兩者都只存在於 1.1.0 之後的開發過程,從未對外發佈過**。伺服器仍只綁 127.0.0.1,
    TLS 與對外網域是 M5。
  - E2E 劇本 16 關全過(401/403/404/400 各就各位);測試 217 → 220。
- **新增:網頁外殼 M4——總覽卡與趨勢圖(刻意提前到 M3 之前:分數沒有趨勢就沒有語境)**。
  `/api/overview`(專案×route:最新分、上次分、方向)+ `/api/trend`(單頁時間序);
  首頁總覽 stat tiles,點卡展開趨勢折線(單序列免圖例、y 固定 0–100、FAIL 點狀態色
  + tooltip 文字併述、末點直標;色盤過 dataviz 六檢)。
- **修正:報告儲存的真實帳(M4 實測改寫規畫前提)**。21 頁站一次 push 的 report.json
  = 10.3MB,不是「很小」——(1) 原文 gzip 入庫(~16:1);(2) 逐條落差**不再進關聯表**
  (實測 36,058 列/9.95MB 且零讀者;詳情端點改從原文 blob 重建,總覽/趨勢只讀
  PageResult)。一次 push 的儲存增量 9.87MB → **0.65MB**。伺服器未發佈,dev 資料庫
  重推即遷移。
- **新增:網頁外殼 M2——落差詳情頁(取代 PPT 那一頁的核心畫面)**。`web/`(React +
  Vite + TS,建置產物落 `wwwroot`,伺服器偵測到就改served、沒建置退回 M1 陽春頁)。
  **「在哪裡」不靠截圖**:report.json 本來就含每個節點的量測座標,詳情頁直接把座標
  畫成工程藍圖(SVG 線框,實線 = 實作量到的框、顏色 = 嚴重度),點一條落差就拉出
  **尺寸標註線**(`paddingRight 20 → 8px` 這種工程圖講尺寸的方式)並虛線疊出設計期望的框
  ——零截圖上傳、零儲存成本,「純數值版先行」的拍板就這樣兌現。
  嚴重度過濾、soft 開關、多頁籤(21 頁的 dogfooding 報告實測:328 張落差卡順跑);
  新端點 `GET /api/runs/{id}/report` 回報告原文,UI 吃 CLI 寫出的同一份契約。
- **新增:`Parity.Server` + `Parity.Server.Data`**(不上 NuGet,部署用)。
  `POST /api/runs`(Bearer 專案 token,只存 SHA-256)收報告落庫(SQLite + EF migrations
  從第一天),`GET /api/runs`、`/runs/{id}` 與最陽春的瀏覽頁;`create-project` 指令
  發 token(只印一次)。M1 綁 127.0.0.1(帳號權限是 M3、對外部署是 M5)。
  報告解析走引擎的 `ReportDocument`/`ReportWire`(信封與序列化設定自 CLI 移入引擎,
  wire 格式逐位元不變)——契約單一來源,伺服器不自己抄一份。
  E2E:離線 demo `check` → `push` → 網頁逐條看得到落差(75/100、6 條 diff、metadata)。

## 1.1.0

介面凍結後的第一個 minor(演進條款第 2 級:量測/配對語意演進,無介面變更)。

- **新增:純字母隨機 id 的連拍實測偵測(F2 的最後一塊)**。`parity snapshot` 現在載入
  頁面兩次,只出現在單邊的 id = 每次載入重新生成的隨機 id(`rkxvdnnzty` 這種純字母亂碼,
  0.13.0 的字元啟發法認不出、實測認得出,且零誤判——穩定 id 兩次都在,絕不誤標)。
  測到隨機 id 時:以「實測穩定的 id 白名單」重拍(錨點只用名單內的 id,其餘走結構路徑),
  並把白名單存進快照信封(選填欄位 `stableIdAnchors`);`parity check` 擷取現場頁面時
  用同一份名單,兩邊 selector 生成規則一致,配對才成立。
  - 相容性:沒有隨機 id 的站,快照**連 key 都不多一個**、行為與 1.0 完全相同;
    舊快照(無此欄)照現行行為讀。演進條款第 2 級(量測語意演進)= minor。
  - 代價:`parity snapshot` 每個 target 多載入一次頁面(有隨機 id 的站再多一次重拍);
    check 不變。
  - 邊界誠實列:動態出現/消失的元素(隨機顯示的公告)其 id 會被白名單漏收,
    該元素改走結構路徑——錨點次穩,但不會誤配。
- **修正:參考截圖一律來自「被凍結的那一拍」**。截圖字典後拍覆寫先拍,連拍偵測的
  探測擷取與 `--stabilize` 的連拍原本會把截圖覆寫成探測那一拍——凍結的樹與參考截圖
  來自不同次載入,serve UI 的疊框會對不齊(`--stabilize` 自 0.13.0 起即有此縫,
  這次一併補上)。探測性擷取不再拍截圖(`ImplRef.CaptureScreenshot`,引擎 API 加法)。
- **修正:隨機 id 警告訊息的計數語意**。原寫「N 個 id 每次載入重新生成」,但 N 數的是
  兩次載入的單邊 id 字串總數(2 個隨機元素會報 4),照字面去頁上找 N 個元素會找不到
  ——改為「N 個 id 字串只出現在兩次載入的其中一次」,數字與語意一致。

## 1.0.0

**介面凍結宣告。** 本版不新增功能——它是一個承諾:**以下六個契約面自此凍結,
破壞任何一面即升 major**。逐項審查與決定過程見
`docs/Parity 1.0 介面凍結審查.md`(2026-07-22 盤點,2026-08-11 六面全數拍板)。

1. **`parity.config.json` schema**——全部欄位與有效值凍結,**含容差預設值**
   (sizePx 2 / spacingPx 2 / colorDeltaE 2.0 / fontSizePx 0.5 / positionPx 4)。
2. **CLI 介面**——子指令、旗標(space-only 格式)、**exit code 契約**:
   `0` 通過 / `1` 落差超 gate / `2` 執行錯誤 / `3` 配對可信度不足。
3. **GitHub Action inputs**——kebab-case 名稱與預設值;**新增選填 input = minor,不算破壞**。
4. **`report.json`**——`schemaVersion` 信封;`severity`(`none/minor/medium/serious/critical`)
   與 `status`(`mismatch/missing`)為**封閉集**(新增成員或改拼寫 = major);
   `unmatched[].reason` 與 `nodes[].matchedBy` 為**開放集合**(消費端必須容忍未知值、
   已知值拼寫不變;當前字彙表由 README「報告字彙表」一節維護)。
5. **baseline SQLite schema**——EF Core migrations 為正式演進路徑;
   舊 db(含 `EnsureCreated` 時代)開啟時自動接管。
6. **`parity.snapshot.json`**——`schemaVersion` 信封;**1.x 內新版永遠讀得動舊檔**;
   量測/selector 語意演進使舊基準過時時,工具必須明確提示重拍(不得靜默誤報)。

**演進條款**(量測演進的版本語意,自本版起為承諾):

1. 上述六面的介面破壞 → **major**
2. 量測語意演進(量得更準、配對規則變化,可能需重拍基準)→ **minor**,
   CHANGELOG 開頭顯著標示「升級必做」(0.11.0 格式)
3. 預設值調整(容差、gate 預設)→ **minor** + 顯著標示
4. 行為完全不變的修正 → **patch**
5. **minor 若需要重拍基準,工具必須大聲失敗並給指引**(如 `randomized-id` 提示、
   配對可信度 exit 3)——不得靜默給錯誤結果

**GitHub Action 自本版起提供移動式 `@v1` tag**(跟隨最新 1.x;之後每個 1.x 發版把 `v1` 前移)。

### 隨版收錄(0.14.0 之後的變更)

路線 B 補測(2026-08-26,Wikimedia Codex;完整發現見
`docs/野生實查-2026-08-11-路線B-figma方言.md` 補測一節)的直接產物:

- **修正:`parity.map.json` 與 config 同樣允許 `//` 註解與尾逗號**(B9)。原本 config
  允許、map 不允許——兩個檔並排放,照 config 的習慣在 map 檔寫註解會直接炸 JSON 解析錯。
  注意:`parity map` 儲存時整檔重寫,手寫註解會消失(註解適合純手寫維護的 map 檔)。
- **修正:Figma API 403 的錯誤訊息把「token 過期」列為候選原因**(B10)。Figma 個人
  token 建立時就選定效期,過期後回 403,樣子跟 scope 不足/檔案指錯一模一樣——原訊息
  只指向 scope/fileKey,野外實踩查了半天才找到真因。
- **README 補「Figma 檔怎麼挑 frame」指引**(B2/B9 承諾的文件債):挑 screen-level 不挑
  變體總表、kit 佔位字直接上 map 檔、免費方案額度是「天」級的三個實測教訓,兩版同步。

## 0.14.0

**1.0 介面凍結審查收官**:六面全數拍板(含 2026-08-11 補盤的面 6 與演進條款),
唯餘發版當下的機械動作。本節的變更是拍板的直接產物:

- **新增:`parity.snapshot.json` 頂層 `schemaVersion` 信封**(審查面 6,對齊 report.json
  的 0.10.0 決定)。新檔為 `{ "schemaVersion": 1, "root": {...} }`;**無版本欄的舊檔
  (含手寫 design JSON)視為 v1 照吃,零破壞**;讀到比自己新的版本給明確錯誤,不靜默失敗。
- **README 補「報告字彙表」**(審查面 4 開放集合決定的配套義務):severity/status 為
  封閉集,reason/matchedBy 為開放集合(解析端容忍未知值),當前值一覽。

以下四項是 1.0 前的文件與供應鏈收尾,不影響既有介面:

- **修正:`parity version` 在原始碼建置下自報錯誤版號。** csproj 的 `<Version>` 寫死
  `0.13.0` 而 tag 已 v0.13.1,任何非 CI 的建置都會自稱 0.13.0。改為固定佔位值
  `0.0.0-dev`(版號的唯一真相源是 tag,release 以 `-p:Version=` 覆蓋),並讓 `version`
  改印 InformationalVersion:本機建置顯示 `0.0.0-dev+db22749`,發行版顯示
  `0.13.1+db22749`——bug 回報直接帶著 commit。
- **變更(輸出格式):`parity version` 現在會多帶一段 `+<commit>`。**
  `parity 0.13.1` → `parity 0.13.1+db22749`。commit 編號由 SourceLink 在建置時填入,
  截為 7 碼。**若你有腳本在 parse 這一行,請改成取 `+` 之前的部分。**
  CLI 輸出是 1.0 要凍結的介面之一,所以刻意在 1.0 之前調整;1.0 之後再動就得升 major。
- **新增:`scripts/verify-readme-facts.ps1`(CI 每次跑)。** 兩份 README 的測試條數、
  累計發佈版數、Action 的 `@v` pin 對著實際情況與 CHANGELOG 比,不一致就紅;
  `-Update` 一鍵重貼。**首度執行就抓到測試條數寫 195、實際 197。**
  `release.yml` 另加一道「tag 必須等於 CHANGELOG 頂端版本」的把關。
- **新增:`SECURITY.md`。** 私下通報管道(GitHub private advisory)、0.x 只支援最新版的
  支援範圍、in-scope/不算漏洞的界線,以及給使用者的加固建議(pin Action 版本、
  Figma token 只給 `file_content:read`、別把 Action inputs 接到不可信文字)。
- **強化:`action.yml` 不再把 `inputs` 直接內插進 `run:`。** `config` / `target` /
  `version` 等一律改走 `env:` 再以 shell 變數引用;呼叫端若把 input 接到 PR 標題、
  issue 內文這類不可信來源,原本會變成 runner 上的指令。行為不變,介面不變。

## 0.13.1

- **修正:0.6.0 之前建的 baseline db 開啟即炸**(`no such column: s.Score`)。0.10.0 的
  EF migration 自動接管假設「legacy schema 恰好等於 InitialCreate」——只對 0.6.0+ 成立,
  更早的 db 連 Score 欄都沒有(0.6.0 是手動 ALTER 加的);標完 InitialCreate 後 EF 認定
  schema 已最新,缺欄永遠不會補。接管前先檢查並補上歷史缺欄。
  **v0.13.0 的三通路發佈驗證抓到的**:parity-action-test 的 db 是 0.2.0 建的——又一個
  自家樣本(全部 0.6+)量不出的盲區;既有的接管測試用「現在的 model」EnsureCreated,
  天生就有 Score,所以也抓不到。新增用 raw SQL 重現 0.2.0 schema 的回歸測試。

## 0.13.0

**首輪野生實查的產物**(對照 XamlContrast 的外部專案實查;方法與完整發現見
`docs/野生實查-2026-08-10-路線A-snapshot.md`):8 個公開網站 × snapshot 模式,
6 個發現全部是自家 dogfooding 樣本(同作者、cornhsu.com 21 頁)量不出來的。

- **修正:深 DOM 讓 snapshot 落地/回讀 crash**(F1)。Wikipedia 條目頁(約 31 層巢狀)
  擷取成功、序列化炸掉——擷取端早已為此放寬 `MaxDepth`,但落地(`ReportJson`)與回讀
  (`JsonDesignSource`)沒跟上。兩處補齊 512,同一個教訓修完整。
- **修正:隨機 id 根治**(F2)。React `useId` / CSS-in-JS 的隨機 id 每次載入重新生成,
  拿它當 selector 錨點 = snapshot 凍住的路徑下次載入必失效。擷取端偵測高熵 id、
  改走結構路徑(nth-of-type),路徑跨載入穩定——MDN 實測未配對 48 → **0**。
  舊 snapshot 若凍有隨機 id selector,該節點列為 `randomized-id` 並提示重跑一次
  `parity snapshot` 完成遷移(那些節點在舊版本來就永遠配不到,遷移只會變好)。
  純字母隨機字串(rkxvdnnzty)仍分不出來,但結構路徑讓它不再是問題。
- **修正:SVG 當葉子**(F3)。內部繪圖指令(path/g/defs)沒有 padding/字體語意,動畫下
  nth-of-type 又不穩(tailwindcss.com 實測 44 個 unmatched、兩次配對數不同)。svg 本身
  照量,內部不展開。既有 snapshot 若凍有 SVG 內部節點,重拍一次即可對齊。
- **新增:`parity snapshot --stabilize`**(F4)。連拍 3 次、比對擷取樹,列出「會動」的
  區域(廣告輪播、動畫、lazy 媒體;收攏到最高的不穩定祖先),並給可直接貼進 config 的
  `ignore` 建議——MDN 實測一次抓出 79 個不穩定區域。
- **修正:auto-name 假配對的尺寸合理性防線**(路線 B 實查 B3)。通用圖層名(Content/
  Button)會在無關頁面撞到同名元素,產生 critical 級荒謬落差。實測數據:假配對面積比
  148×~703×,正當配對全部 ≈1×——面積比 >16(雙軸各 4×)拒當配對,理由列
  `size-implausible`。已知極限:同尺寸撞名(16×16 圖示對 16×16 圖示)幾何分不出來。
- **修正:Figma API 429 的錯誤訊息(兩層)**。被限流時原訊息提示「查 scope/fileKey」,
  把人帶去錯的方向;而且免費方案的方案級額度一撞就是「天」(實測 Retry-After 367422 秒
  ≈ 4.3 天),說「等一下」也是誤導——現在把 `Retry-After` 讀出來換算成分/時/天講,
  並提醒已抓過的 frame 走 `.parity/cache` 不受影響。
- **修正:超深頁面的錯誤訊息講人話**(F1 殘留)。超過 512 層 JSON 深度時,原生訊息是
  誤導的「object cycle」——snapshot 落地與 designFile 回讀兩處都包成「DOM 巢狀超過
  支援上限(約 250 層),用 ignore 修剪最深的區域」。
- **修正:分數不再四捨五入進成 100**(F5)。99.5% 忠實被進位成 100,「100/100」與
  GATE FAIL 同框(Stripe 實測 3306/3322)。滿分保留給「全部忠實」,差一個節點就是 99。

### Onboarding(DX 實查 D1/D6)

從 NuGet 實裝 0.12.0 以「第一次接觸的開發者」身分走完整旅程後的兩個修正
(方法與完整觀察見 `docs/野生實查-2026-08-11-DX開發者視角.md`):

- **`parity init` 範本與完成訊息並列兩條路**(D1)。原範本是 Figma-first,但工具
  「五秒內第一次綠燈」的最快路徑是 snapshot 模式(不需要 Figma)——沒有 Figma 檔的人
  在第一分鐘就被範本勸退。範本以註解附上 snapshot 替代寫法(設定檔解析本就吃註解),
  完成訊息分「有 Figma / 沒有 Figma」兩條路。
- **frame 找不到的錯誤訊息把人接住**(D6)。「init 範本的 frame "10:2" × snapshot 基準」
  是新手必撞組合,原訊息只說找不到——現在列出設計 JSON 裡實際存在的 id,並講明
  snapshot 的慣例:frame id 就是 target 的 route(例如 "/")。

## 0.12.0

**對外語言統一為英文。** 引擎行為、報告 schema、exit code、CLI 介面(指令與旗標名稱)全部不變 ——
這一版只換「使用者讀到的字」。之所以升 minor 而非 patch:輸出文字是有人在 grep 的東西
(CI log 判斷、PR 留言樣板),換語言對他們是破壞性的。

- **CLI 全面英文化**:`--help`、所有子指令用法、錯誤與例外訊息、`check` / `lint` / `snapshot` /
  `baseline` / `serve` 的執行輸出。動機:本套件掛在 GitHub Marketplace、npm 與 NuGet 上,
  介紹文字與關鍵字都是英文,但裝起來之後 CI log 與錯誤訊息全是中文 —— 非中文使用者
  裝得起來卻讀不懂。
- **貼上 PR 的 Markdown 報告英文化**:標題、還原度摘要行、落差表欄位(Element / Property /
  Expected → Actual / Severity / Suggested fix)、相對基準的變化清單、未配對區塊。
- **`parity serve` 的報告 UI 英文化**(含 `parity map` 的互動配對流程),`<html lang>` 改為 `en`。
- **`action.yml` 的 description 與 8 個 input 說明英文化** —— 這些直接顯示在 GitHub Marketplace
  頁面與編輯器的 workflow 補齊上。
- **NuGet 套件 description 英文化**;npm 平台包的 description 一併(原本是中文,而主套件是英文)。
- **README 改為英文為主、中文並存**(`README.md` / `README.zh-Hant.md`,互相連結)。
  `README.md` 會同時被打包進 nupkg 與 npm 主套件 —— 原本 nuget.org、npmjs.com 與
  GitHub Marketplace 上的說明頁全是中文,但關鍵字與套件描述是英文。

### 其他

- **移除 `bootstrap-npm-arm64.yml`**:它是 0.10.0 為了首發兩個新的 arm64 平台包而寫的一次性
  workflow(npm 的 OIDC 信任發布無法建立全新套件,只能更新既有的),檔頭就寫明「用完即可刪」。
  平台包早已存在並改由 OIDC 接手,workflow 與其依賴的 `NPM_TOKEN` secret 都該收掉 ——
  留著等於讓「repo 內零長效金鑰」這件事破一個洞。
  **注意:secret 本身要另外到 repo settings 手動刪除。**
- **CI 補三件事**(對齊 PolyMigrate 的 CI 形狀):`dotnet format` 排版守門、
  ubuntu/windows/macOS 三平台的建置與測試矩陣、以及 **pack → `dotnet tool install` → 實跑**
  的煙霧測試。最後一項針對的是 0.9.1 的真實事故:在 ubuntu 上 pack 成功、Windows 使用者
  裝了直接 Driver not found —— 只在單一平台建置永遠看不出這種事。
- **新增 `.editorconfig`**(排版慣例的單一來源)與 **`.github/dependabot.yml`**(nuget +
  github-actions)。dependabot 對這個 repo 特別有意義:`Parity.Storage.csproj` 手工把
  `SQLitePCLRaw` 釘在 3.0.3 以蓋掉 EF Sqlite 傳遞進來的 NU1903 高風險版本,那個判斷
  現在完全靠人記得回頭看。
- **ROADMAP 清掉一條已解的殘留**:「EF `EnsureCreated` 無 migration」仍列在已知盲點,
  但 0.10.0 已改走正式 EF migrations。
- 全 repo 套一次 `dotnet format`(純空白排版,無行為變更)。

## 0.11.1

**0.11.0 的修法不完整,這版才真的修好。**如果你已經升到 0.11.0 並重拍過基準,升到這版**要再重拍一次**(0.11.0 拍的基準有機率是壞的)。

- **改用「撐高視窗」而非「捲過整頁」觸發進場效果**:0.11.0 的作法是快速捲過整頁再捲回原位。漏掉的關鍵是 **IntersectionObserver 回報的是「callback 送達當下」的相交狀態,不是「當時捲到那裡」**——捲太快,送達時元素已離開畫面 → 回報未相交 → class 永遠不會加上。捲得越快、機器越忙,漏得越多。

  中間還試過「每站停留到版面穩定才前進」,**仍然不夠**:元素還沒被觸發時版面本來就是靜止的,「穩定」的條件在 callback 送達前就已成立,等待形同虛設。實測約三分之一的擷取仍是壞的。

  現在不靠等待,改用**幾何**保證:量測前把視窗高度暫時撐到整頁高,所有元素同時落在畫面內,IntersectionObserver **必然**全部觸發;等版面吃下變化後還原視窗高再量。class 一旦加上就不會被移除,所以還原後元素仍在展開後的位置。撐高有 20000px 上限(防無限捲動頁面)。

  **attach 模式(Electron 活視窗)刻意跳過撐高**——改使用者的視窗大小會被看見,違反「不留痕跡」。

  共用的等待條件也改了:先無條件等 N 輪、再開始要求「連續數次簽章相同」。先前兩版都栽在「靜止 ≠ 已定案」,把最小等待寫進共用函式,避免同樣的思路再溜回來。

- **修正 0.11.0 的驗證方法缺陷**(這是當時會誤判的根本原因):0.11.0 的「12 輪全數通過」是**固定一份基準、反覆跑 check** 得到的——但拍快照本身也是一次擷取,也會輸掉同一場競速,那份證據只測了一半。本版改成**每輪重拍基準**再 check:10 輪、10 份獨立基準、14 次完整擷取全數通過。

## 0.11.0

**升級必做:重拍快照基準**(`parity snapshot`)。這版修正了「捲動觸發的進場效果」的量測,**用捲動進場動畫的站台,量測值會改變**——0.10.x 以前拍的基準不重拍會整批誤報。是修正而非新功能,但因為破壞既有基準的相容性,依 0.x 慣例升 minor 而不是 patch。

- **量測前讓版面定案,修掉進場動畫造成的 flaky 與系統性量錯**:凍結 `transition` 只保證元素**不再動**,不保證它停在**最終狀態**。捲動觸發的進場效果(IntersectionObserver 加 class,例如 `.reveal{transform:translateY(28px)}` → `.reveal.in{transform:none}`)其初始狀態本身就是位移的,凍結後就永遠停在動畫第 0 格。造成兩種錯:
  - **flaky**:首屏邊緣的元素,IO callback 有時趕得上擷取、有時趕不上——同一份 HTML 兩次量到差 28px
  - **系統性量錯**:首屏以下的元素 IO 永不觸發,一直量在未展開狀態,而非設計意圖的版面

  修法(`SettleScript`):凍結之後,以視窗高為步距**走過整頁**叫醒所有 IntersectionObserver、捲回原位(attach 模式不留痕跡),再**等版面簽章連續兩次相同**才擷取——順便涵蓋字型換置等其他「晚一步」的版面變動。動畫已凍結,所以 class 一加上去版面瞬間到位,不必等 transition 的時間。腳本自身有步數(200)與幀數(40)上限,不會把擷取拖住;實測 21 頁的真實網站用到 2–16 步、2–7 幀,離上限很遠。

  dogfooding 實證(cornhsu.com,21 頁):**修正前 6 輪中 3 輪 GATE FAIL,修正後 12 輪全數通過**。差值正好是該站 `.reveal` 的 translateY(28px),全站 25 個節點的量測值因此改變(方向一致:改為已展開的位置)。

  這與 0.9.1「量測時凍結動畫/轉場」是同一類問題的下一層:那次解決的是「動畫還在動」,這次解決的是「動畫根本沒被觸發」。

- **新增 `SettleCaptureTests`**:目標元素放在首屏之外,IntersectionObserver 根本不會觸發,所以**不靠時序賭**——退掉修正時穩定失敗(量到 2000+37)。這是 repo 內唯一需要真實瀏覽器的測試,沒裝 Chromium 時印訊息略過;CI 的 `install-browser` 已改排在單元測試之前,確保它在 CI 上真的會跑(靜靜略過等於沒驗)。測試 159 → 160 條。

## 0.10.1

純文件版,引擎與 CLI 行為不變。之所以要為文件發一版:README 會**打包進兩個通路**(NuGet 的 `PackageReadmeFile`、npm 主套件由 `prepare.mjs` 複製一份),套件頁顯示的是**打包當下那份**——修在 repo 裡不發版,nuget.org 與 npmjs.com 就一直停在舊數字(前例:0.9.4)。

- **成果表數字補到現況**:測試 154 → **159 條**(實跑確認);NuGet 共 13 版(→ v0.9.3)→ **共 19 版**(→ v0.10.1,含本版)。154 是 0.9.5 更新的,之後幾版加了測試沒同步。
- **npm 平台從 4 個補成 6 個**:0.9.x 加了 win32-arm64 / linux-arm64,安裝說明沒跟上,漏講了兩個平台。同一批漏改的還有 `prepare.mjs` 檔頭註解(「五個資料夾」→ 七個)與 `npm/cornhsu-parity/package.json` 的 `optionalDependencies`(只列 4 個平台;發布時 `prepare.mjs` 會用實際建出的平台整份覆寫,不影響已發佈的包,但當範本讀會誤導)。
- **README 兩處 action ref 更新為 `@v0.10.1`**。
- **`Parity.Cli.csproj` 的 `<Version>` 跟上**(原停在 0.9.3):release 一律以 tag 版號 `-p:Version` 覆蓋,發出去的包版號本來就對,但**本機建置**的 `parity --version` 會報錯的版本。順手加註解說明這個值只是本機預設,免得下次有人以為改它會影響發布。

## 0.10.0

1.0 介面凍結前的清理——這些是**破壞性變更**,刻意趁 0.x(改介面免費)一次做掉;1.0 後同樣的改動要升 major。動機:報告與 baseline 資料庫即將被「另一個獨立升版的讀者」(規畫中的網頁儀表板)與別人的 CI 依賴,單一使用者 / 單一版本時看不出的接縫,現在先補平。

- **`report.json` 加頂層 `schemaVersion`**:原本是裸陣列,無從辨識格式版本。改為 `{ "schemaVersion": 1, "reports": [...] }`,未來格式演進時消費端(`parity report` / 未來的 `parity push` 伺服器)有據可判、能相容處理。讀到無法辨識的舊格式給明確訊息,不靜默失敗。
- **報告裡的框改用 `width`/`height`(原 `w`/`h`)**:報告是跨工具契約,自我解釋的欄位名勝過縮寫(C# 內部維持 `.W`/`.H`,只改 wire format)。**讀時向後相容**:`BoxJsonConverter` 寫出 `width`/`height`,但讀時 `w`/`h` 舊檔照吃——升級後新工具讀得動 0.9.x 產的舊快照 / 報告,**不必重拍**(反向:0.9.7 讀不了新檔,無解,那支已發佈)。
- **null 欄位改顯式輸出**:`unit` / `delta` 等為 null 時原本整個 key 消失,消費端得判斷 key 存不存在。改為一律輸出 `null`,契約少一個「有時消失的 key」的坑。
- **exit code 拆分 gate / 可信度**:配對可信度不足(結果不可信,通常是 url/frame 設定錯)從 gate fail 分出來,回獨立的 `3`(落差超門檻仍是 `1`、執行錯誤仍是 `2`)。CI 分得清該修設定還是修實作。
- **量測還原頁面 `transform: scale`**(規畫書 4.6 的已知盲點):祖先的 `scale()` 會讓 `getBoundingClientRect` 量到縮放後的幾何,與設計對不上。擷取時累積祖先縮放係數、把 box 除回版面座標系(padding 等 computed style 不受 transform 影響,不動)。無 transform 時輸出逐位元不變(零回歸);實測 scale(0.5) 頁對未縮放基準 100/100 PASS。
- **baseline schema 演進改走 EF migrations**:原本靠 `EnsureCreated` + 土砲 `ALTER`,對已 commit 進 repo 的舊 db 無法演進。改為正式 migration;**既有(EnsureCreated 建、無遷移史)的 db 首次開啟時自動接管**(先標記 InitialCreate 為已套用再 Migrate),不因「表已存在」而爆。`Microsoft.EntityFrameworkCore.Design` 只在產新 migration 時暫時加回(常駐會帶入 NU1903 高風險的 `System.Security.Cryptography.Xml`),流程見 `Parity.Storage.csproj` 註解。

## 0.9.7

- **npm 發布步驟改為冪等**:同一版號若已在 npm 上就跳過,不再讓「重跑或補跑 workflow」因為 `npm publish` 對已存在版本報錯而整條紅掉。發布是可安全重試的動作。

## 0.9.6

- **npm 改用 OIDC 信任發布,移除長效 token**:發布憑證改由 GitHub Actions 的 OIDC 當場換取,不再於 Secrets 存放長期有效的 npm token——少一顆會外洩、要輪替的長效金鑰。

## 0.9.5

- **新增 npm 發布通路,支援 `npx cornhsu-parity`**:除了 `dotnet tool install`,沒有 .NET SDK 的使用者(前端/CI 常見)現在也能直接 `npx` 跑。主套件是啟動腳本,實際執行檔拆成 `parity-<platform>-<arch>` 平台子套件,靠 optionalDependencies 只裝當前平台那顆(自帶 .NET 執行環境,使用者機器免裝 SDK)。組裝邏輯抽到 [npm/prepare.mjs](npm/prepare.mjs) 而非塞進 workflow YAML:版號要同步五個 `package.json`、還要刪掉 Playwright 自帶的 node,寫成腳本才讀得懂、也能本機驗。
- **文件:定位主軸改以「能否自動化」為主**,比較對象換成真實同類工具;成果一覽測試條數更新 147 → 154。

## 0.9.4

- **文件:README 補上 NuGet / CI 徽章與作品集回連**,作品集連結改用無副檔名網址。純文件版,引擎與 CLI 行為不變。

## 0.9.3

Dogfooding 回報的 CLI 安全性修正——「查詢動作」絕不能變成「破壞性寫入」:

- **子指令不再靜默忽略未知參數**:未知旗標、多餘的位置參數、缺值,一律報錯 exit 2。之前 `--taget`(typo)會被吞掉,「只重拍一頁」靜默變成「全站重拍」;現在 typo 直接被擋下。
- **每個子指令都認得 `--help` / `-h`**:印該指令用法後 exit 0。之前 `parity snapshot --help` 會**直接執行 snapshot 把基準無聲覆寫**——查詢變破壞性寫入,最要命的一類事故;現在查詢就只是查詢。用法文字重構為單一來源(主 help 與子指令 --help 共用,不漂移)。
- **snapshot 覆寫前自動備份**到 `.parity/snapshot.bak.json`——站台壞掉時誤拍基準可救回。刻意不用 `--force`:重拍基準是日常動作,摩擦要加在事故上,不是加在正當流程上。
- `parity baseline` 未知子指令改為報錯 exit 2(原本印說明卻回 0)。

## 0.9.2

- **修 NuGet 包只含 linux-x64 Playwright driver**:release 在 ubuntu runner 上 `dotnet pack`,Microsoft.Playwright 預設只複製「建置當下平台」的 driver,做出來的包缺 `win32_x64/node.exe` 與 darwin——Windows/macOS 使用者裝了任何指令都報 `Driver not found`,連 `install-browser` 都失敗。修法:Parity.Cli 設 `PlaywrightPlatform=all` 收齊五個平台的 node(工具是給各平台 CI 用的,不挑平台;包約 237MB,低於 nuget.org 250MB 上限)。已本機 pack 實測:`dotnet tool install` 後 `install-browser` 與指令皆正常。

## 0.9.1

Dogfooding 首日(cornhsu.com 作品集,16 頁、近 4,000 節點)逼出的兩個修正:

- **量測時凍結動畫/轉場**:進場 `transition` 與 `infinite` 動畫會讓同一頁兩次擷取量到不同座標(flaky 誤報)。現在擷取前注入 `animation/transition: none`,量完移除(attach 模式不在使用者的活 app 留痕跡)。量的是設計意圖的版面,不是動畫中途格。已知限制:凍結樣式不 cascade 進 shadow DOM。
- **snapshot 視窗自我參照修正**:快照 frame 原本記 body 尺寸,check 用它開視窗 → 捲軸再吃 16px、`100vh` 變成整頁高,必然落差。改記「拍照當時的視窗尺寸」,check 在完全相同的渲染條件下重現。實測:16 頁連續兩輪 check 全綠。

## 0.9.0

設計師的兩個方向(討論結論:同一顆引擎的薄外殼,不另開套件):

- **`parity lint`(design lint)**:只看設計稿,驗值是否落在 design token 允許集合——顏色(ΔE 容差內命中即過)、fontSize / padding / itemSpacing / cornerRadius(等於任一尺寸 token 即過)。違規附「最近的 token」建議;有違規 exit 1 可進 CI;某維度沒定義 token 就不 lint 該維度(沒規範就不裝有規範)。不開瀏覽器、不需要實作端。
- **`parity check --reverse`(反向檢視)**:設計師照現有頁面重畫/改版時,「期望」= 現況(實作)、「實際」= 設計稿——給設計師的 diff 清單,不做把關(exit 0)。console/report.json/Markdown 全部同向交換,與 `--baseline` 互斥。

## 0.8.0

實作端覆蓋率的兩塊大拼圖:

- **Shadow DOM / iframe 走訪**:擷取腳本改走「組合樹」——open shadow root、`<slot>` 實際塞進的內容、同源 iframe(含 `srcdoc`)全部看得到、比得到,web components 網站不再整塊隱形。內部座標平移回外層頁面座標系;selector 以 `host >>> 內部路徑` 表示。closed shadow root / 跨域 iframe 拿不到 → 誠實跳過;map 檔 selector 搆不到 shadow 內(`data-parity` 不受限)。實測:shadow 內改背景色、iframe 內改尺寸都精準抓到,demo 輸出零變化。
- **RWD 多斷點**:同一 URL 各斷點對各自的 Figma frame 就能測(渲染視窗 = frame 尺寸,media query 自然生效)——這其實一直可行,本次補上文件、實測(桌機綠/手機紅的精準隔離),並新增 target 級 `width`/`height` 覆蓋(frame 寬 ≠ 視窗寬的少數情況;snapshot 也吃)。
- M6 雲端外殼:明文**不做**(除非出現真實使用者)——設計 QA 是上線前的活,報告分享 PR 留言已覆蓋;決定記 ROADMAP。

## 0.7.0

**M5 下半完工,M1–M5 全部收官**——兩種新設計來源:

- **`parity snapshot`(重構守門)**:把「現在跑著的畫面」凍結成設計基準(JSON + 參考截圖),之後 `check` 保證不跑版——visual regression 的數值版。凍結節點的 Id = CSS selector,配對走新的「selector 身分」關(第 0 關),100% 確定性;不需要 Figma、不經設計來源就能拍。實測:快照 vs 同一頁 = 100/100;模擬重構改壞(色、gap)→ 精準抓到,連 gap 變大擠縮卡片寬度的連鎖後果都如實報出。
- **`ImageDesignSource`(一張圖 + 標註)**:`designImage`(PNG/JPG)搭配標註檔(= DesignNode JSON,`fill` 可省略——顏色由引擎從圖片對應區域取樣;內縮避開反鋸齒、取樣格點眾數;TEXT 字色刻意不取樣,可手填)。這是 XD/Sketch/PS 等**其他設計工具的萬用轉接頭**:匯出圖片就能上車。新依賴 SixLabors.ImageSharp(純 managed)。
- 設計工具支援的明文決定(見 ROADMAP):XD 不做(Adobe 已棄養)、Sketch 門留著等真需求、未來優先 Penpot。

## 0.6.0

給「還沒被服務到的角色」的兩個功能(延續 0.2–0.5 的方向:每個角色從「知道有錯」到「知道下一步」):

- **Figma deep link(設計師的入口)**:設計來源是 Figma 時,Markdown 報告與本機 UI 的圖層名連回 Figma 的那個節點(`node-id`),點一下直接跳到圖層。JSON 設計來源不受影響。
- **還原度走勢(PM 的方向感)**:
  - `baseline save` 順手把當下分數存進快照;`baseline list` 多一欄分數 = 走勢時間軸。
  - `check --baseline` 顯示「基準 75/100 → 現在 83/100(↑ +8)」;Markdown 報告表頭同步(PR 留言就看得到方向)。
  - 本機 UI header 直接顯示還原度分數(之前 UI 竟然沒有分數)。
  - Storage 第一次 schema 演進(加 `Score` 欄):用「加欄位、已存在就略過」的最小遷移,舊 `parity.baseline.db` 直接相容(舊快照分數顯示「—」),實測過 0.4 版的 db。

## 0.5.0

- **新比對維度:相對位置(`offsetX`/`offsetY`)**——補上規畫書 4.8「比相對位置」的承諾,抓得到「尺寸顏色全對但擺錯位置」(例如 badge 從右上角跑到左上角)。設計原則是「寧可漏、不可誤報」:
  - 只比**自由擺放**(非 auto-layout、無 padding)容器的子節點——版面容器的位置由 padding/gap 決定,那邊已有比對。
  - 參照優先取「最近的可靠兄弟」邊(同排/同列、非 TEXT、尺寸 FIXED),沒有才用父層邊——一個元素偏掉不會讓後面整排被連坐。
  - TEXT 不當比對目標(inline/置中的 DOM 文字框 ≠ Figma 文字框);上方只有文字兄弟時 Y 誠實跳過(位置是流經不可靠行高累積的)。
  - 新容差 `tolerances.positionPx`(預設 4);`compare.position: "none"` 可整個關閉——這個欄位從裝飾品變成真的開關。
  - 實測:符合設計的頁面 100/100 零誤報;badge 跑位精準報一條 critical;demo 輸出與之前完全相同(零新雜訊)。
- **修報告 UI:左側清單點了展不開**。`<summary>` 的 click listener 設 `open=true` 會被瀏覽器緊接著的原生 toggle 翻回去 → 落差詳表永遠展不開、清單高亮也沒同步。改為不與原生開合打架:選取只同步高亮(不重建 DOM),開合交還給 `<summary>` 原生行為。另:未配對項目補 `dataset.id`(高亮同步用)、摘要第二行標明「落差數」(它數的是落差條數,不是節點數)。

## 0.4.1

全量程式碼檢視(為 M5 下半暖身)揪出的七項修正:

- **報告口徑一致**:Markdown 表頭的「忠實實作」計數與還原度分數用同一判準(純軟落差節點算忠實)——修掉「100/100 卻 11/12 忠實」的自相矛盾標題。
- **多 Electron 目標**:CDP 連線改按 endpoint 各一條;之前多 target 指向不同 `cdp:` 端點時,第二個會沿用第一條連線抓錯 app。
- **長輪詢/websocket 頁面**:`networkidle` 等不到就退回「DOM load + 緩衝」照常擷取,不再等滿 30 秒炸掉整份報告。
- **`baseline save` 拒存不可信基準**:0 配對時存下的會是空基準(之後所有真實落差全變「新增」),現在直接拒存並說明。
- **設定驗證**:`gate.failOn` 拼錯、`minMatchRate` 超出 0–1,載入時就給看得懂的錯誤。
- **每角不同圓角**:Figma `rectangleCornerRadii` 取 top-left(與實作端讀 `border-top-left-radius` 口徑一致),之前整個不比。
- 小項:報告 UI 配對方式補「容器」標籤;map+watch 同開時儲存配對不再重掃兩次;設計 frame 尺寸為 0 時給明確錯誤(之前把 0 傳給 Playwright 炸出無關錯誤)。

## 0.4.0

整潔項清空:

- **新指令 `parity report`**:從既有 `.parity/report.json` 重生 Markdown 報告,免重掃(`--in` 指定來源、`--md` 寫檔,預設印 stdout)。CI 上傳的 report.json artifact 抓下來就能在本機重現同一份報告。
- **現代色域**:顏色解析新增 `oklch()` 與 `color(display-p3 …)`(OKLCH→OKLab→sRGB、P3 線性矩陣轉換;超出 sRGB 色域 clamp)。`lab` / `rec2020` 等仍不支援。
- GitHub Actions 升版:checkout@v7、setup-dotnet@v6、upload-artifact@v7(脫離 Node 20 淘汰警告)。
- 內部:check / serve / report 的報告 JSON 序列化設定抽共用 `ReportJson`,避免兩處定義漂移。

## 0.3.0

ROADMAP 已知盲點全數清空的版本:一個功能修補 + 兩條主打路徑的真實實證。

- **補 gate 盲點:0 配對不再假 PASS**。gate 先驗「配對可信度」:完全 0 配對或設計端 0 節點 → GATE FAIL 並附原因(通常是 url/frame 指錯);`--baseline` 模式也不豁免(殘缺的現況會把 baseline 的一切誤判成「修好」)。另加選配 `gate.minMatchRate`(0–1)配對率門檻。CLI / Markdown 報告 / serve UI(badge tooltip)都會顯示不通過的原因。
- **Action 消費者流程實證通過**(純驗證紀錄):外部 repo(parity-action-test,實證後已轉私人)以 `@v0.2.0` 跑真 PR——main 綠、壞 PR 打紅 + bot 貼還原度報告、追加 commit 後留言原地更新。
- **CI `--baseline` 實證通過**(純驗證紀錄):main 留既有落差 + commit `parity.baseline.db` + `baseline: true` → CI 綠;PR 新增落差 → 精確只擋新增那條,留言帶「相對基準」區塊。順手修 action.yml 裡 baseline 說明的過期路徑(`.parity/baseline.db` → `parity.baseline.db`)。

## 0.2.0

首版 0.1.0 之後累積了一大批功能與強化。

### 新功能
- **Electron 桌面 app 支援**:target url 用 `cdp:http://host:port`(可加 `#url片段` 指定視窗)attach 進活視窗抓 DOM。
- **回歸把關(baseline)**:`parity baseline save|list` + `parity check --baseline`。以 SQLite(`parity.baseline.db`)存基準,只擋「相對基準新增/惡化」的落差——已有一堆落差的專案也能漸進導入。
- **報告會說話、會幫忙**:
  - 還原度分數(0–100)。
  - `parity check --md <path>` 輸出 Markdown 報告(分數 + 落差表 + 建議修法)。
  - **建議修法**:把每條落差翻成可直接套的 CSS,並可對齊 design token(`tokensFile`)。
  - 落差照「衝擊度」(嚴重度 + 畫面面積)排序。
- **GitHub Action**:CI 還原度把關,並自動在 PR 貼/更新還原度報告留言。
- 現代 CSS 顏色語法(`rgb(37 99 235 / .5)`、`color(srgb …)`);ΔE 納入 alpha(半透明合成到白底)。

### 修正與強化
- 真實網站:修深度巢狀擷取 crash、auto-layout 幾何誤報(讀 Figma layout sizing)、配對脆弱(容器 LCA 推論 + 同文字消歧)。
- baseline 鍵加 selector(避免重複圖層名誤判);baseline 檔預設放 repo 根(可 commit,CI 才吃得到)。
- serve 資安:擋 DNS-rebinding / CSRF(Host + Origin 檢查);靜態檔 `Cache-Control: no-cache`;報告 UI 左選→右側疊框高亮+捲動。
- Action:fork PR 不再誤紅;PR 留言超長截斷。
- GitInfo 讀 stream 的 deadlock 隱患、token 索引跨型別碰撞、還原度分數與 gate 判定一致(純軟落差不扣分)等。
- 測試 49 → 100。

## 0.1.0

- 引擎核心:設計/實作兩棵樹 → 正規化 → 配對 → 數值 diff + 容差 + CIEDE2000 色差。
- CLI:`parity check` / `serve` / `map` / `init` / `install-browser`。
- 本機報告 UI(Kestrel 綁 127.0.0.1)+ 互動配對。
- 網頁實作來源(Playwright);Figma / 本機 JSON 設計來源。
