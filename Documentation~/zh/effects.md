---
title: "效果图层"
parent: "简体中文"
has_children: true
nav_order: 7
lang: "zh"
description: "在 Unity 中用 WhimTex 构建纹理效果。为图层或组添加描边、SDF、法线贴图、高斯模糊和运动模糊，同时保持源可编辑。"
permalink: "/zh/effects/"
translations: "en/effects.md,ru/effects.md,zh/effects.md"
previous_page: "zh/symmetry.md"
next_page: "zh/blending.md"
---

# 效果图层

效果图层可以创建描边、柔化图像，或将纹理细节转换为表面起伏。
它们保持源可编辑，因此你无需重建效果即可调整它。

文档的 [Pixel Scale](preview.md#裁剪扩展或缩放画布) 会放大像素距离，例如 Outline 宽度、SDF 距离、Blur 和 Sharpen 半径以及 Normal Map 平滑半径。输入值保持不变：半径 3 在 Pixel Scale 为 2 时使用 6 个画布像素。内置 Shader FX 的像素尺寸也使用同一倍率；颜色、角度和无单位系数保持原有含义。

根据结果的作用位置选择：

| 类型 | 所在位置 | 修改对象 |
| --- | --- | --- |
| **Effect Layer** | Layers 中的独立行 | 所选来源，例如为隐藏的 Shape 创建 Outline。 |
| **FX** | 所选图层的 FX 区域 | 该图层的图像。预设和 HLSL 参见 [Shader FX](shader-fx.md)。 |
| **Shader** | Layers 中的独立行 | 下方的合成图像。参见[作用范围](shader-fx.md)。 |
| **Post FX** | Canvas View 的预览控件 | 仅改变显示，不修改保存的像素。参见 [Post FX](post-fx.md)。 |

## 选择效果

使用 Layers 底部的 **+**：

| 目标 | 图层 | 初始设置 |
| :--- | :--- | :--- |
| 为形状描边 | Outline | 宽度、柔和度以及内侧/外侧位置。 |
| 基于到边缘的距离生成遮罩 | SDF | 源通道、Threshold 和 Max Distance。 |
| 创建表面起伏 | Normal Map | Height Map 或 Texture。参见 [Normal Map](normal-map.md)。 |
| 柔化图像 | Blur | Mode → Gaussian，然后是 Radius。 |
| 创建运动拖尾 | Blur | Mode → Linear 或 Circular。 |
| 恢复边缘清晰度 | Sharpen | Strength 和 Radius。 |
| 接合相对的纹理边缘 | Make Seamless | Method、Channels、各方法的边缘和混合设置，以及可选的 Poisson Correction。 |

## 选择效果使用的对象

| Input | 来源 |
| :--- | :--- |
| Previous | 同一组中效果正下方的图层。 |
| Specific | 在 **Target** 中指定的图层或组。 |
| All Below | 效果下方可见图层的合成结果，包含透明度、混合和 FX。 |

使用 **Specific** 时，从列表选择 Target 或将图层拖入字段。
拖动多个选中图层时使用活动图层。**None (Layer)** 表示尚未指定来源。

Previous 和 Specific 可使用隐藏来源。对于组，隐藏组本身，不要隐藏需要保留的子图层。
只读取组内容，不包含其后方背景。

**All Below** 限于当前组，即使组为 Pass Through；在顶层则使用文档下方图层。
空堆栈透明，Target 字段隐藏。
不透明背景也会让合成 Alpha 完全不透明，基于 Alpha 的 Outline/SDF 因此无法分离背景上的轮廓。
需要这些轮廓时使用 Specific 或单独的来源组。

## Outline 和 SDF

**Outline** 添加边框。**SDF** 将到轮廓的距离转为渐变，可用于遮罩、发光或高度轮廓。
两者都保持来源可编辑。

### Outline：描边与填充

选择 **Source Channel**（默认 Alpha，也可选 Red、Green、Blue 或 Luminance），
然后将描边放在边缘内侧、外侧或两侧。

| 设置 | 可见效果 |
| :--- | :--- |
| Width (px) | 描边宽度，支持小数。 |
| Softness (px) | 羽化两侧，不改变 Width。零保留清晰、抗锯齿的边缘。 |
| Offset (px) | 负值向内、正值向外移动描边，不改变宽度。 |
| Color | 描边颜色。 |
| Fill Center / Fill Color | 用独立颜色和透明度填充中心。 |

如果描边与柔和来源脱节，可尝试小幅负 Offset。
要用实心轮廓衬托绘图，将 Outline 放在下方并以 Specific 指定该绘图。
放在上方时填充会覆盖绘图。填充跟随轮廓，而非来源的柔和 Alpha；孔洞保持不变。

### SDF：距离渐变或数据

选择 **Source Channel**：Alpha、RGB 通道或 Luminance，组也支持这些选项。
**Threshold** 确定轮廓，**Max Distance (px)** 确定过渡距离。零表示自动选择距离。

| Output | 结果 |
| :--- | :--- |
| Gradient（默认） | 调色板提供 RGB、HDR 强度及 Alpha，不保留来源 Alpha。 |
| Linear Data | 原始 RGB 0–1 归一化距离，不透明 Alpha，不进行颜色伽马转换。 |
| Multi Channel Data | 仅用于 MTSDF：RGB 保存保留尖角的三个距离通道，Alpha 保存到轮廓的真实距离。 |

默认调色板在 0 为黑、1 为白，使用 **Perceptual** 插值。
**Inverted** 先反转归一化距离，**Profile** 随后调整其形状，再进行调色板采样。
两者适用于 Gradient 与 Linear Data；MTSDF 在这两种输出中使用 RGB 距离的中值。
线性 Profile 保持原样，切换 Output 保留调色板和反相设置。

对于 Gradient 与 Linear Data，**Position** 选择距离区域：Outside、Inside、Center（两侧）或 **Signed**（默认）。
Signed 内部值低、外部值高；Profile 前轮廓对应 0.5。
**Inside Distance** 与 **Outside Distance** 分别控制两侧范围，零继承 Max Distance 或自动范围。
在这两种输出中，**Contour Offset (px)** 为正时扩张形状，为负时收缩。

制作浮雕时使用 Linear Data 或灰度渐变，并用 Profile 调整高度。
默认调色板下，两种 Output 从内到外的亮度方向一致。

需要保留尖角的距离纹理时，选择 **Distance Algorithm → MTSDF** 与
**Output → Multi Channel Data**。RGB 保存保留尖角的有符号垂直距离/伪距离，
Alpha 保存到平滑亚像素轮廓的真实有符号欧氏距离。Alpha 是距离数据，不是透明度。
每个通道的轮廓值为 0.5，内部值较低，外部值较高。**Max Distance** 为四个通道设置
统一的对称范围，超出范围的值限制在 0 或 1。Position、Contour Offset、Inside/Outside Distance、
Inverted、Profile 和调色板不改变此输出。合成或导出原始 RGBA 数据时，请选择
**Rendering → Blend Mode → Overwrite**。Normal 混合会把 Alpha 当作覆盖率，可能改变数据。
普通 FX 或效果图层直接读取此独立 SDF 图层时会收到其 RGBA 通道；组或 All Below 输入使用合成图像。
导出时选择线性编码并保留 RGBA。
选择其他算法会把此 Output 切换为 Linear Data。重建轮廓可能略微改变细小拐角与亚像素细节，
不能精确再现原始连续曲线。

### 来源边缘与距离质量

**Source Offset (px)** 移动 SDF 来源，同时保留画布外轮廓的影响。
**Source Edges** 可选 Transparent（默认）、Clamp、Repeat（包括跨接缝距离）或 Mirror。
它无法恢复已被来源图层裁切的内容。

SDF 和 Outline 以文档像素为单位计算距离。缩小视图时会对着色后的结果进行过滤，
因此细轮廓仍会影响画布和图层预览的颜色。Round AA 的四种 Source Edges 模式均支持
8192 × 8192 画布。其他算法可能更早达到工作尺寸上限，尤其是使用 Repeat 或较大偏移时。

在 Round AA 正下方的 Drawing 图层上绘画时，画布上的轮廓会随笔触同步更新。
如果只需要较窄的 SDF 效果，可在 **Max Distance** 中设置所需距离。
设为 **0** 时，一笔就可能改变整个画布的明暗。

**Distance Algorithm** 为 Outline 与 SDF 提供十种抗锯齿模式：

| 算法 | 结果 |
| :--- | :--- |
| Round (Antialiased)，默认 | 圆润的欧氏偏移，保留原有 Round AA 效果。 |
| Sharp (Antialiased) | 延伸轮廓边形成斜接，保留尖角。 |
| Bevel (Antialiased) | 用直线斜角切平偏移轮廓的拐角。 |
| Diamond (Antialiased) | L1 距离，形成沿计算坐标轴的菱形偏移。 |
| Square (Antialiased) | L∞ 距离，形成沿计算坐标轴的方形偏移。 |
| MTSDF | 通过三个距离通道保留尖角；Alpha 保存到轮廓的真实距离。 |
| AAEDT + 8SED（实验性） | 根据像素覆盖率估计栅格边界；较宽的外轮廓仍然圆润。 |
| Contour AA（实验性） | 测量到当前栅格阈值边界上亚像素直线段的距离；向外扩展时拐角变圆。 |
| Corner Fit AA（实验性） | 根据多个像素拟合拐角两侧，并验证局部抗锯齿覆盖率，再生成有界尖角连接。 |
| Spring Simulation（实验性） | 接受几何上安全的弹簧松弛，无需整体匹配源图像的抗锯齿覆盖率，再使用与 Corner Fit AA 相同的局部拐角验证及有界尖角连接。 |

选择 **Corner Fit AA** 可试验从栅格恢复尖角。它从原始 Contour 边界开始，根据多个像素
拟合拐角两侧，并在局部重新进行抗锯齿栅格化以验证候选拐角。相交或未通过验证的延伸会被
拒绝；不确定的区域保留原始轮廓。尖角连接仅作用于已验证拐角的局部区域，
当另一条边界更近时，其影响会连续减弱，避免远处拐角主导距离场。
这是实验性混合方法，不能保证从任意栅格恢复尖角。

**Spring Simulation** 先自动对原始轮廓进行弹簧松弛。只要结果在几何上安全，就会接受，
无需整个松弛后轮廓与源图像的抗锯齿覆盖率匹配。弹簧力、位移限制与拓扑保护仍然保留；
后续局部拐角抗锯齿拟合仍与 Corner Fit AA 共用。形状可能相对源图像发生局部偏移，
不保证画质更好或渲染更快。它改编自
[Matusovic、Parakkat 与 Eisemann（2023）](https://doi.org/10.1111/cgf.14743)的交互式像素画
去像素化研究。论文自身不生成 SDF；此模式未复现完整的交互工具或其 C++ 实现。
两种模式都使用现有的标量输出设置。

在这两种模式中，**Threshold** 将所选通道重新映射为像素覆盖率；Outline 使用固定中点。
对软遮罩、模糊以及不代表覆盖率的数值，拟合只能近似处理。**Miter Limit** 切平过长的
已验证连接，不能使不确定的拐角通过验证。**Contour Merge (px)** 无效。
SDF 可输出 Gradient 或 Linear Data，不支持 Multi Channel Data。默认仍为 Round AA，
原有八种模式的行为不变。

这两种模式用于试验，暂不替代现有算法。复杂星形中，已验证尖角与回退圆角混合后，
内部仍可能出现明显的过渡条带。跨越图像边界的开放轮廓保留原始几何。
缺少抗锯齿覆盖信息或耗尽拐角拟合预算时，会保留进入拟合阶段时的几何；
对于 Spring Simulation，这可能已经是松弛后的轮廓。

源图像准备完成后，调整距离范围、曲线、渐变与 Outline 宽度会复用距离场。修改 Miter Limit
会复用轮廓并重新计算距离场；修改源图像、阈值、通道或准备方式需要重新准备源图像。

修改 Miter Limit 时的距离场重算也会复用预先计算的拐角参数。

选择 **Contour AA**，可将基于线段的边界与 Round AA 比较。它在源像素之间插值定位阈值
交点，并连接成有限直线段，不进行轮廓拟合、平滑、拐角恢复、合并或尖角延伸。
它测量当前栅格边界，无法恢复丢失的细节。Contour AA 是独立于 AAEDT 的算法，不生成
MSDF 通道。**Source Channel**、**Threshold**（Outline 使用固定中点）、**Source Edges**、
偏移及输出设置沿用现有行为。**Miter Limit** 和 **Contour Merge (px)** 对它无效；
SDF 可输出 Gradient 或 Linear Data。默认算法仍为 Round AA。
质量比较仍属实验，不保证对所有输入都有改善。

选择 **AAEDT + 8SED**，可将其栅格边界估计与默认 Round AA 比较。
此模式假定每个 Alpha 值表示清晰边缘所围图形在像素内的面积覆盖率。
模糊、羽化或任意透明度无法还原精确几何；将其他 Source Channel 用作覆盖率时也有同样限制。
SDF 的 **Threshold** 设置覆盖率中点，Outline 使用固定中点。
阈值取最小值或最大值时，输入按二值遮罩处理。AAEDT 估计边界，不延伸尖角；
**Miter Limit** 和 **Contour Merge (px)** 对它无效。SDF 输出可用 Gradient 或 Linear Data。
默认算法仍为 Round AA。AAEDT 为实验模式，不保证精度或速度优于 Round AA。

Sharp 与 Bevel 描述轮廓偏移，不是欧氏距离。Outline 与 SDF 使用相同的 **Miter Limit**，
影响 Sharp、Corner Fit AA 和 Spring Simulation：默认 4，范围 1–64。减小它可更早切平过长的尖角。Diamond 与 Square 取决于
坐标轴方向，因此旋转轮廓会改变偏移形状。Sharp、Bevel、Diamond、Square 与 MTSDF
根据多个轮廓采样点估计拐角两侧，避免像素采样产生斜向切口。
在生成偏移拐角前合并相交的重建区域，内部接缝不会产生额外斜角。
孔洞和真正独立的小尖端会保留。重建仍可能改变亚像素细节，
不能精确再现原始遮罩。Round 保留原有 AA 效果。
抗锯齿平滑边缘，同时保留所选拐角形状。
Sharp 和 MTSDF 仅在拐角两侧都有足够直线支持时保留延伸。安全上限为 4：
特别尖的角（约小于 29°）、微小细节或重建不确定的拐角可能变圆，以避免远距离尖刺。
将 Miter Limit 调到 4 以上也不会关闭此保护。MTSDF 还会用有限轮廓距离检查可疑的
RGB 过渡；被修正的区域可能不再那么尖锐。

SDF 使用 Sharp 或 MTSDF 时，实验性 **Contour Merge (px)** 可合并同一轮廓中相邻且接近的顶点，
不会通过此设置合并不同的轮廓环。范围为当前渲染分辨率下的 0–2 像素，默认 0 表示关闭，
与距离过渡宽度无关。其他算法保留该值但不使用，并隐藏此控件。
单次处理从距离最短的合格相邻顶点对开始，用其中点替换该对，每个原始顶点最多参与一次。
若出现拓扑冲突，则撤销整批合并；现有拐角保护仍然生效。
短小细节可能发生位移，不能保证恢复尖锐的拐角。

所有模式中，Outline 使用 Source Channel 的 50% 阈值，SDF 使用 Threshold。
未达到阈值的区域不会形成轮廓。

## Blur

添加 **Blur**，然后在 Properties 中选择 **Mode**：**Gaussian**、**Linear** 或 **Circular**。
只会显示相关的控件；切换模式会保留它们的设置。

### Gaussian

增大 **Radius** 可让图像更柔和。可从小值开始清理边缘；
对大而柔和的形状使用更大的半径。

**Strength (%)** 控制强度：0% 显示原始图像，100% 给出正常模糊，
最高 400% 会让半透明区域更浓密，而不改变半径或提亮颜色。
高于 100% 的值不会改变完全不透明的区域。

要一起模糊多个图层：

1. 将它们放入一个组，并在其上方添加 Blur，将 Mode 设为 Gaussian。
2. 让 Input 保持 Previous。
3. 隐藏组本身，只显示模糊结果。
4. 调整 Radius 和 Strength。

### Linear 和 Circular

选择 **Linear** 可获得直线拖尾。**Distance (px)** 设置长度，**Angle (deg)** 设置方向。
选择 **Circular** 可获得旋转拖尾，然后设置 **Center** 和 **Arc**。

**Direction** 决定拖尾相对于源的位置：围绕它、在它之前或在它之后。
**Strength** 低于 100% 会恢复更多清晰的原始图像。
高于 100% 会让半透明拖尾更浓密，但不会让它们更长。

## Sharpen

添加 **Sharpen** 可增强局部边缘对比度，同时保持源图层的 Alpha 不变。
选择 **Gaussian** 可进行常规反锐化；**Adaptive** 使用局部边缘方向一致性遮罩，优先增强连贯边缘，减少对微弱、无方向细节的锐化。
**Strength (%)** 控制强度（0–400%），**Radius (px)** 控制以画布像素为单位的比较距离。
**Threshold** 设置锐化细节的最低对比度。**Noise Reduction** 仅在 Adaptive 模式下进一步抑制不规则细节；它不会移除源图像中已有的噪声。**Halo Suppression** 限制边缘过冲。
**Channels** 可处理 RGB 或亮度；**Edges** 决定源边界外的采样方式：Transparent、Clamp、Repeat 或 Mirror。
该操作会保留 HDR 颜色值。
编辑过程中 WhimTex 使用更快的近似计算；操作结束后会重新计算更高质量的 Gaussian 加权结果。

## Make Seamless

在纹理或组上方添加 **+ → Make Seamless**，选择 **Input**；若只需要处理结果，可隐藏来源。
启用 **Tiled** 比较重复图像的边缘。

| 方法 | 连接方式 | 主要取舍 |
| --- | --- | --- |
| **Offset Blend** | 混合偏移半个周期的副本。 | 适合作为噪声和表面纹理的起点；颜色和重复细节可能改变。 |
| **Mirror** | 将对边反射到过渡条带中。 | 容易调整，但可辨认的细节可能显得镜像对称。 |
| **Screened Poisson** | 平滑校正对边的不匹配。 | 也可能改变中心和其他边缘；不负责重建连续细节。 |
| **Patch Quilting** | 从源图寻找条带，沿差异较小的路径拼接。 | 可能保留更清晰的细节，但会重复图案，平滑噪声上仍可能看到拼接线。 |

新图层使用 **Offset Blend**。Offset Blend 和 Mirror 初始为 **Blend Width 20%**、**Transition Start −25%**，并启用 **Poisson Correction → All Edges**。
所有复制边缘和两个镜像轴初始开启。切换方法保留各自设置；已有图层沿用保存值。

### 边缘与通道

**Channels → R / G / B / A** 选择接收结果的通道，初始全部开启。
关闭 A 可保留原透明度；关闭全部通道则跳过接缝处理。
后续 FX、Mapping 和图层混合仍可能改变图像。

方形控件选择当前步骤处理的边缘：

- **Copy Edges：**Offset Blend 的四条边独立选择。
- **Mirror Direction：**所选边接收对边的反射。再次点击关闭该轴，点击对边反转方向。两个轴都开启时也连接角落。
- **Patch Edges / Poisson Edges：**对边成对切换。**Top & Bottom** 垂直重复，**Left & Right** 水平重复，**All Edges** 启用两个方向。两对都可以关闭。

关联边一起高亮；点击中心反转选择。
Mirror 的中心在任一轴开启时关闭两轴，再次点击启用 Left To Right 和 Bottom To Top。
关闭某步骤会使其依赖字段变灰，但不禁用方形控件或另一处理步骤；数值保留。

**Poisson Correction 有独立的边缘选择。** 即使复制、镜像或条带匹配关闭，校正仍可运行。

### Offset Blend

| 控件 | 作用 |
| --- | --- |
| **Blend Width (%)** | 复制条带宽度：2–50%，默认 20。 |
| **Transition Start (%)** | 条带内的淡出起点，而非相对整个画布：−100…95%，默认 −25。此前副本完全生效。 |
| **Contrast Compensation / Strength (%)** | 减少混合造成的对比度损失。默认开启；Strength 0–100%，默认 100。 |

降低 Transition Start 会加宽过渡，0 从边缘开始，正值收窄过渡。
负值把过渡延伸到画布外，可能重新出现接缝。**Poisson Correction** 可减轻接缝，但改变 Transition Start 不会自动切换校正。

条带在角落重叠，最少宽两像素。关闭 Poisson Correction 时，条带外像素保持不变，仅有浮点与透明度舍入差异。
对比度补偿近似保留分布，并非完全一致。关闭它或设 Strength 为 0 会跳过直方图分析。

### Mirror

**Blend Width (%)** 设置过渡宽度。**Falloff** 越大，反射越集中于目标边缘。
镜像条带逐渐淡入原图；没有选中边缘的轴保持不变。

**Transition Start (%)** 相对 Blend Width，范围 −100…95%，默认 −25。
0 保留原淡出曲线；正值推迟并收窄过渡，负值把过渡扩展到画布外，可能重新产生接缝。
它与 Contrast Compensation 可独立使用，也独立于 Offset Blend 的同名设置。

**Contrast Compensation** 默认关闭。直方图补偿可减少镜像过渡的对比度损失，但可能改变颜色，且不能去除镜像图案。
**Strength (%)** 为 0–100；0 使用普通镜像。

### Screened Poisson 与 Poisson Correction

**Radius (%)** 设置校正范围，相对图像短边为 0.5–25%，默认 5。
校正没有硬条带边界。中心亮度仅近似保留；中心和未选择的边缘也可能改变，但只连接选中的边缘对。
亮值可能超出允许范围并被裁剪。Mirror 控件不影响此方法。

Offset Blend、Mirror 和 Patch Quilting 通过 **Poisson Correction** 提供同一种校正：

- 各自拥有独立的 **Poisson Edges**，作用范围不限于复制或匹配条带。
- Offset Blend 和 Mirror 默认开启校正，Patch Quilting 默认关闭。
- Offset Blend 和 Mirror 的 **Automatic Radius** 默认开启：Blend Width 的四分之一，最小 0.5%。Radius 显示计算值；关闭自动模式可恢复并编辑保存的手动半径。
- 校正增加计算时间；在 Tiled 中同时检查对比度与接缝。

### Patch Quilting

仅重建边缘条带，不重新生成整张纹理。

| 控件 | 作用 |
| --- | --- |
| **Patch Width (%)** | 每条处理区域的宽度：2–45%，默认 20。更宽允许更多切线位置，也会修改更多图像。 |
| **Feather (%)** | 每条切线两侧可用对称过渡的比例：0–100%，默认 50。它混合片段，不模糊纹理，也不是 Patch Width 的百分比。 |
| **Search Quality** | Draft、Normal（默认）、High。更高档增加候选数与分析分辨率，计算更慢，但不保证视觉改善。 |
| **Along-Seam Search (%)** | 沿接缝移动来源条带：0–25%，默认 0。0 不移动候选；位移在端点渐隐而不循环，细节可能拉伸。 |
| **Seed / Random** | 选择另一个可复现的匹配；不同种子可能得到相同结果。 |
| **Channel Matching** | **Linked**（默认）为所选通道共用片段与切线；**Independent** 分通道匹配，适合打包数据，不适合保留颜色和透明彩边。 |

Feather 0 保留硬切线，100 使用不会越出条带或打开接缝的最大对称过渡。
极窄条带中不同百分比可能看不出差别；只有一个输出像素时没有羽化空间，分析条带过窄时使用居中切线。
关闭 Poisson Correction 时，条带外像素保留，只有舍入差异。

**Contrast Compensation** 默认关闭。Feather 大于 0 时，它可减轻过渡中的对比度损失。
**Strength (%)** 为 0–100。校正考虑源与候选的相似性，可能改变颜色。
Strength 或 Feather 为 0 时不计算；Feather 为 0 时该控件不可用。
两轴都开启时，第二次搜索使用第一次校正后的结果，因此可能选择不同片段。

### 预览与计算

- 来源保持可编辑，修改会更新结果，不会被该图层烘焙。
- Patch Width 与 Feather 在松开滑块后应用。Quilting 计算可能暂时阻塞编辑；更高质量和更广搜索需要更多时间。
- 小尺寸预览可能选到不同片段和切线。全画布预览模式通常将长边限制为 512 像素。导出前选择 **Pencil** 但不要绘画，并启用 **Tiled** 检查完整分辨率。

**旧文档：**Feather 保存值直接按百分比读取，不迁移（16 即 16%），外观可能改变。
打开不会自动重写文件。
后续变换与 FX 可能破坏无缝性，还应检查最终合成。

脚本与代理参见 [Make Seamless 参数参考](../AgentAPI.md#make-seamless-settings)和 [clipboard 示例](../Examples/Clipboard/seamless-noise.json)。
若要修复区域而非连接对边，使用[内容感知填充](selection.md#根据现有纹理细节填充)。

## 正确保持边缘

模糊效果有一个 **Edges** 设置：

- **Transparent：** 淡入空白区域。
- **Clamp：** 延伸边缘颜色。
- **Repeat：** 环绕；对无缝纹理很有用。
- **Mirror：** 在边界处反射图像。

Normal Map 提供 **Clamp**、**Repeat** 和 **Mirror**，没有 **Transparent**。

对于无缝工作，既要设置效果的 Edges，也要启用 [Tiled preview](symmetry.md)。
