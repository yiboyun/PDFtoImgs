# PDFtoImgs

[下载 Windows x64 便携版](https://github.com/yiboyun/PDFtoImgs/releases/latest/download/PDFtoImgs.exe) · [查看版本记录](https://github.com/yiboyun/PDFtoImgs/releases)

Windows 11 x64 本地 PDF 转图片工具。复制 `PDFtoImgs.exe` 即可使用。程序依赖系统自带的 .NET Framework 4.8 和 Windows PDF 组件，无需安装其他 PDF 阅读器。

![PDFtoImgs 主窗口](tests/window.png)

## 使用

1. 双击 EXE，选择或拖入一个或多个 PDF。同一路径的文件只添加一次。
2. 选择 JPG、PNG、BMP 或 TIFF，设置清晰度。默认 JPG 质量 95%，第 10 档为 300 DPI。十档依次为 72、96、120、144、168、192、216、240、270、300 DPI。提高分辨率无法还原扫描件原本缺失的细节。
3. 点击“开始转换”。例如 `D:\资料\合同.pdf` 的第一页默认保存为 `D:\资料\合同\0001.jpg`。自定义目录时直接在所选目录下创建“合同”文件夹。重复转换使用“合同 (2)”等新目录。
4. 每批结束后自动移除已成功转换的 PDF，失败或取消的任务可重试。底部保留转换结果和打开目录按钮。批量跨目录转换时，按钮打开最近成功写入图片的输出根目录。

取消后保留已完成的图片。需要密码的文件请先解密。页面超过一亿像素时请降低清晰度。无写入权限时请改用可写的输出目录。

## Windows 11 右键快速转换

先把 EXE 放在固定位置，在主窗口勾选“添加到 Windows 右键菜单”。右击单个 PDF，选择“显示更多选项” → “PDF 转图片”，也可选中文件后按 Shift+F10。固定使用 JPG、第 10 档、原文件目录。命令行等效调用为 `PDFtoImgs.exe --quick "D:\资料\合同.pdf"`。

注册只对当前用户生效。移动或删除 EXE 前先取消勾选。若已移动，可在新位置重新勾选以更新路径。本程序未进行代码签名。

## 编译和测试

在 Windows 11 x64 上双击 `build.bat`，或在 PowerShell 项目目录执行 `.\build.bat`。编译前关闭已运行的程序。界面和图标嵌入 EXE，运行时无需附带源码目录。

可选测试在项目根目录执行以下 PowerShell 命令，结果写入 tests 下的 output 和各测试 PDF 的同名文件夹。

```powershell
.\tests\smoke.bat
.\tests\smoke.exe 'tests\中文 sample.pdf' tests\output
.\tests\window.bat
.\tests\window.exe 'tests\中文 sample.pdf' 'tests\合同.pdf'
```

窗口测试默认不修改注册表。仅在未注册菜单时，给最后一条命令追加参数 `shell` 可测试注册和移除。
