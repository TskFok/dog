# Dog Bark Responder（犬吠回应器）

面向 Windows 的桌面应用：持续采集麦克风输入，使用本地 **ONNX** 模型（YAMNet 路线）识别类似犬吠的声音，并在命中规则后播放你配置的回应音频。核心检测逻辑与 WPF 壳层解耦，并附带 **xUnit** 单元测试。

**English summary:** A Windows WPF tray app that captures microphone audio, runs a local YAMNet-style ONNX classifier for dog-bark-like sounds, and plays a configurable response clip when the trigger rules fire.

---

## 功能概览

- 使用 **WASAPI**（NAudio）采集麦克风，转换为单声道 16 kHz 浮点 PCM。
- **ONNX Runtime** 推理（`DogBarkResponder.Core`），结合 `models/class_map.csv` 中的犬类相关标签打分。
- 连续两次超过阈值才触发播放；播放与 **冷却**（约 5 秒）避免重复触发。
- 系统托盘与桌面端可更换回应 **WAV/MP3**，并可选择输出设备；默认资源见 `assets/`。
- 每次成功触发回应后写入本地历史记录，重启后仍可在最近活动中查看。

---

## 技术栈

| 区域 | 说明 |
|------|------|
| 运行时 | .NET 10（`net10.0` / `net10.0-windows`） |
| 桌面 UI | WPF + Windows Forms 互操作 |
| 音频 | NAudio（采集与播放） |
| 推理 | Microsoft.ML.OnnxRuntime |
| 测试 | xUnit + `coverlet.collector` |
| 可选模型导出 | Python 3 + TensorFlow / TensorFlow Hub（`scripts/export_yamnet.py`） |

---

## 仓库结构

```text
DogBarkResponder.slnx          # 解决方案（SDK 风格 .slnx）
src/
  DogBarkResponder.Core/      # 预处理、环形缓冲、ONNX 检测、触发规则、设置
  DogBarkResponder.Windows/   # WPF 托盘程序、WASAPI 采集、回应播放
tests/
  DogBarkResponder.Tests/     # 核心检测管线等的单元测试
models/                       # class_map.csv、yamnet.onnx（需自行放置或从脚本生成）
assets/                       # 默认 response.wav 等音频资源
scripts/                      # YAMNet SavedModel 导出辅助脚本（生成到 build/，见 .gitignore）
```

更多说明还可参阅 `models/README.md` 与 `assets/README.md`。

---

## 环境要求

- **开发与发布 Windows 应用**：Windows 10 版本 **19041** 及以上目标 SDK（与 `DogBarkResponder.Windows.csproj` 一致），并安装 **.NET 10 SDK**。
- **仅构建/测试核心库**：在 macOS/Linux 上通常可执行 `DogBarkResponder.Core` 与测试项目（不涉及 WPF 时按命令过滤）；完整 WPF 体验仍需 Windows。

---

## 模型与资源

- 将 **YAMNet 兼容的 ONNX** 放到：`models/yamnet.onnx`（可与仓库中 `class_map.csv` 配套；标签涵盖 Dog、Bark、Yip、Howl、Bow-wow、Growling、Whimper 等）。
- 若需从 TensorFlow Hub 拉取 SavedModel 并更新类表，可在本机 Python 环境中运行：

  ```bash
  cd scripts
  python -m venv .venv-yamnet
  # 激活 venv 后安装 tensorflow、tensorflow-hub，再执行：
  python export_yamnet.py
  ```

  产物目录 `build/` 已被 `.gitignore` 忽略；再将导出的 ONNX（若你的流水线会生成）复制到 `models/yamnet.onnx`。

- 默认回应音：`assets/response.wav`，可在 UI 中更换其他 WAV/MP3。

---

## 还原、测试与构建

```bash
dotnet restore DogBarkResponder.slnx
dotnet test tests/DogBarkResponder.Tests/DogBarkResponder.Tests.csproj
dotnet build src/DogBarkResponder.Windows/DogBarkResponder.Windows.csproj
# 若遇共享编译器缓存问题可尝试：
dotnet build src/DogBarkResponder.Windows/DogBarkResponder.Windows.csproj --no-restore -p:UseSharedCompilation=false -v:minimal
```

---

## 发布（Windows x64 独立部署）

在已安装 .NET 10 SDK 的 Windows 环境执行：

```bash
dotnet publish src/DogBarkResponder.Windows/DogBarkResponder.Windows.csproj -c Release -r win-x64 --self-contained true
```

---

## 运行行为（摘要）

| 项目 | 说明 |
|------|------|
| 分析窗口 | 每 **500 ms** 对最近约 **1 秒** 音频做一次检测 |
| 触发条件 | 连续 **两次** 超过阈值判定为犬吠相关 |
| 抑制 | 播放回应音频期间暂停检测；触发后有约 **5 s** 冷却 |
| 输出设备 | 可选择系统默认输出或指定播放设备；空配置表示跟随系统默认输出 |
| 用户设置 | 保存路径：`%AppData%/DogBarkResponder/settings.json` |
| 触发历史 | 成功播放回应后追加到 `%AppData%/DogBarkResponder/trigger-history.jsonl` |

---

## 许可证

若根目录尚未包含 `LICENSE` 文件，默认**未**声明开源许可证；在对外分发前请自行补充许可条款。
