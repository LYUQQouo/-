# BurningProgControl（Checksum Only）

對應本機常見路徑：

`C:\Users\e6170\OneDrive\桌面\WNC-APP\BurningProgControl-checksum-only\`

## 作用

透過昂科 `ProgCtrl.dll` **只計算工程 Checksum**：

1. `StartServiceSimple`（不掃編程器）
2. 載入既有 APR（`LoadProjectWithLot`，失敗則回退）或由韌體 `CreateProject` 建暫存工程
3. `GetChecksum` / 擴充 Checksum
4. 結束時 `StopService`（若由本工具啟動）

**絕不呼叫 `StartProject`，不執行燒錄。**

## 你遇到的兩段錯誤

### 1）`FileNotFoundException`（D:\ClaudeProject\…）

APR 路徑在這台電腦上**不存在**（多半是別台路徑、已搬移、或未同步）。  
本版會在呼叫 DLL 前先檢查，並提示改用「瀏覽」選真實存在的檔。

### 2）`LoadProjectWithLot 回傳 0`

APR 檔存在，但 ProgCtrl **拒絕離線載入**。常見原因：

- APR 內嵌的 BIN/HEX 路徑已失效（舊磁碟機／舊資料夾）
- Multi `DevType`／裝置型號比對限制
- 服務被其他 MultiAprog 佔用

本版處理：

1. 記錄 `GetResult`
2. 改試 `LoadProject`
3. 若同目錄有 BIN/HEX，且你有填晶片資訊 → **建暫存工程取 checksum**（不改原 APR）
4. 否則給出可操作的 A/B/C 建議

## 建置

```bat
cd BurningProgControl-checksum-only
dotnet build -c Release
```

執行檔：

`bin\Release\net8.0-windows\BurningProgControl.exe`

（亦提供 `dist\win-x86\` 預建套件。）

需 [.NET 8 Desktop Runtime x86](https://dotnet.microsoft.com/download/dotnet/8.0) 與 `C:\ACROVIEW\MultiAprog\ProgCtrl.dll`。
