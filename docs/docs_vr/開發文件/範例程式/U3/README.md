# U3 範例程式

本資料夾的 C# 範例已與 `unity-vr/Assets/_Project/Scripts/Tutorial/` 同名腳本同步。使用共用 repo 時直接用 Unity 專案內的腳本，不要再複製第二份；只有重建新專案或檔案遺失時才複製。

- [RightStickLook.cs](RightStickLook.cs)／[RightStickLook.inputactions](RightStickLook.inputactions)　右搖桿左右轉身；暫停／追蹤／UI 閘控與回中後恢復。
- 自動接線與驗證工具：repo 的 `unity-vr/Assets/_Project/Editor/RightStickLookSetup.cs`，Unity 選 **Tools → AudioBugs → Configure CaptureLab Right Stick Look**。

- [RepairSequence.cs](RepairSequence.cs)　回收時依實收量播放粒子，可接正式建物動畫。
- [RecycleProgress.cs](RecycleProgress.cs)　正確放入儲存槽後播放回收進度，結束才啟動修復。
- [StorageSlotRecycle.cs](StorageSlotRecycle.cs)　左手抓放儲存槽、檢查固定凹槽並觸發回收。
- [StorageSlotView.cs](StorageSlotView.cs)　依已收集群數顯示儲存槽填格。
- [ScanFeedback.cs](ScanFeedback.cs)　準心掃描圈、雷達音效及掃描／捕捉震動回饋。
- [CaptureModelPreview.cs](CaptureModelPreview.cs)　成功捕捉後在捕捉器 Raw Image 顯示精細版模型。
- [ReturnToStartGuide.cs](ReturnToStartGuide.cs)　修復完成播放一次返回起點語音，暫停及新場重置。
- [EndingSequence.cs](EndingSequence.cs)　起點淡黑、開信動畫及兩版正文。
- [TutorialGuide.cs](TutorialGuide.cs)　語音、字幕及獨立實作教學。
- [SessionHud.cs](SessionHud.cs)　左上 SAN 與下雨文字。
- [CatcherControls.inputactions](CatcherControls.inputactions)　右手捕捉與 A 鍵。
- [EncyclopediaIcon.shader](EncyclopediaIcon.shader)　圖鑑未收集圖像低飽和。

[開始實作 U3](../../工作包/U3.md)｜[全部工作包](../README.md)
