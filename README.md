# TextAnalysisTool — 修改说明

本次提交（分支：fix/null-wndproc）包含以下变更：

- 修复：在 `LineCollectionDisplayListBox.WndProc` 的 WM_PAINT 路径加入空值保护，避免在未初始化显示行集合时产生 NullReferenceException。
- 修改：移除顶部的 `TabControl` 选项卡栏，改为使用单个主 `Panel` 管理各页面的显示（简化 UI，移除了占位文字 `[No file]`）。
- 清理：添加并提交 `.gitignore`（忽略 `bin/`、`obj/` 等构建产物）。
- 文档：添加此 `README.md` 说明本次变更与运行方法。

构建与运行：

1. 在项目根目录运行构建：

```powershell
dotnet build TextAnalysisTool.csproj -c Debug
```

2. 运行程序（Windows）：

```powershell
dotnet run --project TextAnalysisTool.csproj -c Debug
# 或直接运行生成的 exe: .\bin\Debug\net8.0-windows\TextAnalysisTool.exe
```

分支与推送：

- 本地分支：`fix/null-wndproc`。
- 我已尝试将该分支推送到远程 `origin`（GitHub），请检查仓库 https://github.com/feemo529/TextAnalysisTool 是否已收到推送。若需要我可以打开 PR 或改为使用 SSH 推送。

注意事项：

- 已通过 `dotnet build` 本地编译验证（Release/Debug 均未更改项目文件）。建议在目标场景下运行并手动触发绘制路径以验证 NRE 已彻底解决。

如果你希望我：

- 继续推送并在 GitHub 上创建 PR（需要远程权限/认证），或
- 回退为保留 Tab UI 的实现（保留旧行为），

请告知下一步。谢谢。

