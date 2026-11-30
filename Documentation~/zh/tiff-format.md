---
title: "TIFF 文档"
parent: "简体中文"
nav_order: 13.1
lang: "zh"
permalink: "/zh/tiff-format/"
translations: "en/tiff-format.md,ru/tiff-format.md,zh/tiff-format.md"
previous_page: "zh/saving.md"
next_page: "zh/shortcuts.md"
---

# TIFF 文档

需要可编辑的 WhimTex 文档和 Unity 纹理时，保存为 TIFF。
双击同一个文件可以编辑图层，将它指定给材质则使用已保存的图像。
这两种用途都不需要另行导出。

## 文件包含什么

一个 `.tiff` 包含最后保存的合成图像、可编辑图层与 FX，以及 Drawing 像素。
File 图层仍引用源纹理，请将这些资源保留在项目中。

**Precision** 控制保存图像的 8-bit 或 Float32 精度。Mipmaps、压缩、精灵切片和平台覆盖
仍使用 Unity 的标准导入设置。具体选择请参阅[保存与纹理设置](saving.md)。

## 加载与保存

包含大量图层和 FX 的文档现在打开得更快，托管内存分配也更少。
所有设置、连接以及旧文件读取能力均保留。

较长的 Shape 虚线列表、Morph 引导线、画笔参数和文档历史也会完整保存并在
重新打开后恢复。现有几何限制不变。如需返回旧版本，请先用 **Save As** 保留副本。

按 **Ctrl+S** 更新文档，使用 **Save As** 创建另一个 TIFF。Unity 通常显示最后保存的图像；
[Live Update](preview.md#在模型上查看你的绘制) 可以显示未保存的修改。

大型 Drawing 图层按需加载。保存时先准备并检查临时文件，再替换旧 TIFF。
如果源文件在外部发生变化，请重新打开或使用 **Save As**，避免覆盖不同的版本。
出现未读取数据警告或保存中断时，请参阅[文档保护与恢复](saving.md#保留文档的可编辑性)。

## 兼容性

{: .warning }
不要在其他图像编辑器中重新保存 WhimTex TIFF：它可能只保留图像，删除可编辑图层。
需要在其他编辑器中处理时，导出单独的图像，并保留原 TIFF 及其 `.meta`。

当前版本也能打开使用上一种 v1 模型编码的 TIFF。打开不会改写文件；保存时会改用
新的编码。不支持新编码的旧版无法重新打开其中的可编辑模型，因此需要返回旧版时，
请用 **Save As** 保留副本。v1 之前的格式和 `.asset` 文档仍需使用对应的旧版 WhimTex，
不会自动转换。

Gradient、Shape、Group、Boolean Group、Morph Group、Blur、Sharpen、Normal Map 和
Make Seamless 也使用更快的保存路径，保留非活动设置、组内容和输入图层关联。

Vector、SDF 和 Outline 也使用更快的保存路径，完整保留 Vector 曲线和可编辑笔刷蒙版、
距离设置及输入图层关联。Pending 图层占位仍会保留，保存不会重新启动相关任务。

Drawing 和 File 也使用更快的保存路径，保留笔刷设置、HDR 像素、mipmap、
画布外的稀疏图块及源纹理引用。大型 Drawing 纹理仍按需加载。

Text 也使用更快的保存路径，同时保留可编辑文本、布局、填充及原字体不可用时
使用的已保存外观。字体恢复后会重新使用正常的文本渲染。

文档设置和讨论也使用更快的保存路径，保留灯光、UV 网格引用、颜色历史、
评论状态及附件。缺失资源的引用仍会保留，选区附件也保留原始蒙版。

Shader 图层和 FX 的保存速度得到提升，同时完整保留可编辑草稿、最后可用版本、
参数值和预设关联。Shader Graph 也保留节点设置、连接、Sub Graph 和参数分组。
即使使用同一预设，每个图层也独立拥有 FX 参数值。
打开旧 v1 模型时，共用的 FX 会拆分为独立实例，同时保留参数值和连接。
保存时会选择当前数据表示所支持的最早无损版本。更快的图层存储需要当前读取器，
旧文件仍可打开。如需返回旧版，请用 **Save As** 保留原始副本。

Shader 图层与 FX 会保留 Code 和 Graph 中的纹理引用，包括未激活的值和缺失的资源。重新打开后，共享纹理仍保持共享；缺失资源的标识也会保留，便于资源恢复后重新解析。旧文件仍可读取。

[JSON](saving.md#json-文档) 保留可编辑设置，但没有 Drawing 像素或 Unity 纹理。
PNG、JPEG、TGA 和 EXR 只保留导出图像。PSD 保留部分图层与效果；需要全部 WhimTex 设置时，保留原 TIFF。

二进制布局、校验和、限制及加载规则请参阅 [TIFF 文档格式技术参考]({{ '/reference/tiff-format/' | relative_url }})。

来自较新兼容 TIFF 记录的可选字段及其资源会在保存、撤销/重做和复制时保留，因此可能占用更多内存和磁盘空间。修改没有稳定 ID 的集合元素可能需要更新的编辑器。未知类型及不兼容的最低读取版本仍会被拒绝。将此类文档导出为 JSON，需要明确允许丢弃未知二进制字段。
