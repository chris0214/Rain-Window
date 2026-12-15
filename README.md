# VRC Rain Window

**[v1.0.3 · 玻璃雨滴跟随心雨](https://github.com/chris0214/Rain-Window/releases/tag/v1.0.3)**

在玻璃材质上开启「跟随心雨」，雨滴会随心雨的雨量和环境色变化。建议为室内外玻璃分配不同的材质。

支持透明抓屏和轻量免抓屏两种着色器。关闭联动时可继续使用材质本身的设置。

由龙娘ChatGPT6.3Astra 协助DEBUG~爱你喵


面向 VRChat 世界（Unity 2022.3 Built-in 管线）的透明雨窗Shader。

本工程默认兼容单通道实例化立体渲染（Single Pass Instanced VR），支持正反双面观察、窗外半透明云层折射与磨砂模糊，并随附一套由 Houdini 22 离线烘焙的 2K / 4K 循环水流数组与撞击水花贴图。

---

## 包含内容

核心资产位于 `Assets/RainWindow/`，可直接将该文件夹拖入现有的 VRChat 世界工程中使用：

- **Shaders/**
  - `VRChat/RainWindow/TransparentGrabPass`：PC 端主力 Shader。全场景共用单次命名抓屏（`_VRCRainWindowGrab`），支持背景真实折射、圆盘散景与拉丝磨砂、水雾擦除、实时点光/聚光灯高光。
  - `VRChat/RainWindow/LiteNoGrab`：免抓屏轻量版。采用预乘透明度混合，省去全屏拷贝开销，适合远景窗户或 Quest / Android 平台。
  - `VRCRainWindowCommon.cginc`：共用的雨水运动、玻璃表面法线与光照计算代码。
- **Textures/HoudiniRain_V3/**
  - `2K/` 与 `4K/` 两套贴图，分别包含 5 层循环水流贴图（通过 Unity 原生 `Texture2DArray` 切片导入，PC 自动压缩为 BC7，Android 为 ASTC 6×6）和 4 变体 × 16 帧撞击水花图集。
  - `Tex_FlowMotionArray_1K.png`（约 `0.77 MB`，2K / 4K 共用）：由 Houdini 22 粒子真值速度场同步烘焙的 5 层光流运动矢量数组贴图，配合着色器中的「光流慢放补帧」功能，在大幅调低雨水流速慢放时也能保持 60 FPS 丝滑连贯、消除帧间重影与抽帧。
- **Materials/**
  - 预置了微雨清玻、中雨起雾、暴风雨、景深毛玻璃、长虹竖纹、流光水波纹、空心玻璃砖与 Lite 免抓屏共 8 个可直接拖用的材质球。
- **Tools/Houdini22/**
  - 生成水流与撞击水花贴图的 Houdini 22 工程文件与 Python 构建脚本，便于按需修改水滴形态并重新烘焙。


## 快速上手

1. **环境要求**：Unity `2022.3.22f1`（Built-in 渲染管线，建议 Linear 色彩空间），VRChat Worlds SDK `3.x`。
2. **导入与使用**：
   - 从 GitHub Releases 下载 `.unitypackage` 安装包，在 Unity 中通过 `Assets -> Import Package -> Custom Package...` 导入（或直接将源码仓库里的 `Assets/RainWindow` 复制到工程中）。脚本会自动完成 `Texture2DArray` 贴图导入设置。
   - 直接把 `Assets/RainWindow/Materials/` 里的预设材质拖到窗户模型上即可生效；或者新建材质并选择 `VRChat/RainWindow/TransparentGrabPass`，面板会自动绑定默认 2K 贴图，在面板右上角的 **快速预设** 菜单中可一键切换常见玻璃款式与 `2K / 4K` 贴图精度。
3. **使用提示**：
   - **坐标方式**：默认采用 `世界坐标投影 (WorldProjection)`，无论建筑模型的 UV 是否旋转、裁剪图集，或直接用 Unity `Plane` 缩放当窗户，雨滴都会按真实重力垂直下落并保持米制尺寸；若用于会移动的载具车窗（如火车、汽车），在面板中切回 `UV` 模式即可。
   - **渲染队列**：窗外云层建议 `<= 3000`，雨窗保持默认 `3050`，室内靠近窗户的半透明粒子建议设为 `3060` 以上，避免室内粒子被抓屏折射进玻璃里。
   - **景深毛玻璃（`_DepthGuard`）**：该开关依赖相机的 `_CameraDepthTexture`。若 VRChat 场景中没有开启阴影的平行光或深度后处理，相机可能不生成深度图，此时保持关闭即可正常使用均匀磨砂。
   - **低速慢放与光流补帧**：默认开启「帧间插值 + 光流慢放补帧（`_FlowOpticalFlow`）」。即使把全局速度或水流流速倍率调到极慢（如 `0.15×`），着色器也会按 Houdini 烘焙的真值运动矢量对齐相邻帧的水滴位置，避免普通序列帧慢放时常见的双影闪烁；若需进一步省开销，可在材质面板中随时关闭。
   - **Quest 适配**：为 Quest 编译世界时，建议将窗户材质切换至 `VRChat/RainWindow/LiteNoGrab`，并使用 `2K` 贴图档位。

---

## 参考算法与资料

本项目在设计与实现过程中参考并结合了以下公开论文、技术分享与着色器思路：

1. **雨水贴图通道打包与湿润表面光学（Wetness PBR）**
   - 参考 Sébastien Lagarde 的 *Water Drop 2a / 2b — Dynamic Rain and Its Effects*（2012–2013）以及 Sébastien Lagarde & Charles de Rousiers 在 SIGGRAPH 2014 的课程 *Moving Frostbite to PBR*。
   - 借鉴了将水滴切线空间法线（RG）、水痕擦雾遮罩（B）与液滴高度（A）打包进单张四通道贴图的做法，并在水珠擦除玻璃水汽的轨迹上降低粗糙度、提高菲涅尔反射增益，解决半透明雾气被擦除后发灰的问题。
2. **网格水珠生命周期与毛玻璃浸润通透**
   - 参考 Martijn Steinrucken（BigWings / The Art of Code）在 Shadertoy 分享的 *Heartfelt* 雨窗模型。
   - 随机拍打滑落层借鉴了其网格分槽生命周期、尾迹残珠与 `WetClear`（水滴覆盖处作为微凸透镜让毛玻璃恢复清晰）思路，在此基础上改为采样离线烘焙微距水花序列，并使用非递减的走走停停（Stick-Slip）速度积分曲线（$v(t) = 1 - a\cos(\omega t) > 0$）保证水滴严格单向往下滑落。
3. **水流冲刷交互与出生时刻风向锁定**
   - 参考 Evolution Studios 在 SIGGRAPH 2015 分享的 *Driveclub* 雨刮与挡风玻璃雨水耦合思路。
   - 连续水流层的擦除通道会按比例消融拍打层中已静止的旧挂珠（`_FlowEatImpact`）；同时每颗水珠在落地瞬间采样当时的阵风风速锁定滑行倾角，避免风速变化时整扇窗上的旧水痕像钟摆一样左右横摆。
4. **圆盘散景模糊与低差异度噪声旋转**
   - 磨砂与水雾采样使用 Vogel 黄金角螺旋圆盘分布（4 / 8 / 16 Tap），结合 Jorge Jimenez 在 SIGGRAPH 2014 *Next Generation Post Processing in Call of Duty: Advanced Warfare* 中提出的 Interleaved Gradient Noise（IGN）与 Martin Roberts 的广义黄金比例 $R_2$ 序列做逐像素旋转抖动，在少量采样点下打散条带伪影。
   - 长虹竖纹等压花材质在此基础上对采样核做各向异性拉伸，把窗外点光源拉出条状光柱。
5. **物理玻璃体吸收、薄膜干涉与程序化水波压花**
   - 斜视厚边体色基于 Beer–Lambert 吸收定律近似与 Schlick 菲涅尔公式；双层玻璃重影在盒投影反射探针（Box-Projected Cubemap）中引入内壁视差偏移。
   - 珠光镀膜与连续流光水波纹表面参考了 Íñigo Quílez 关于余弦调色板（Cosine Palettes）及双层正弦域扭曲（Domain Warping）的连续场构造方法，以中心差分求导生成平滑无坑洞的压花玻璃法线。

---

## 作者与开源协议

- **作者**：克里斯提亚娜（椰果柠檬冰茶）
- **开源协议**：本项目代码、Houdini 烘焙脚本及随附的 2K / 4K 贴图资产均以 [MIT License](LICENSE) 开源，可自由用于个人或商业 VRChat 世界与 Unity 项目。
- 使用了Gemini辅助进行算法设计
