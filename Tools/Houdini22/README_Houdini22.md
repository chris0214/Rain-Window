# Houdini 22 雨水贴图烘焙说明

本目录存放用于生成 `Assets/RainWindow/Textures/HoudiniRain_V3/` 下水流数组与撞击水花贴图的 Houdini 22 工程与脚本，导出的贴图可随项目按 MIT 协议分发。

## 文件结构

- `VRCRainWindow_V3_Baker_H22.hip`：Houdini 22 烘焙工程文件
- `build_rain_window_v3_h22.py`：节点构建与自动烘焙脚本
- 导出目标目录（`Assets/RainWindow/Textures/HoudiniRain_V3/`）：
  - `2K/Tex_FlowRainArray_2K.png`（`2048×10240`，`1×5` 纵向排布的 5 层无缝水流序列帧切片）
  - `2K/Tex_ImpactSplash_2K.png`（`2048×2048`，4 变体 × 16 帧微距水滴撞击图集）
  - `4K/Tex_FlowRainArray_4K.png`（`12288×8192`，`3×2` 排布的 5 层 4K 水流切片）
  - `4K/Tex_ImpactSplash_4K.png`（`4096×4096`，4K 微距水滴撞击图集）

## 重新烘焙步骤

在 Houdini 22 中打开 `VRCRainWindow_V3_Baker_H22.hip`，打开 Python Source Editor 执行（将路径替换为本地 `Tools/Houdini22` 目录）：

```python
import importlib
import sys

sys.path.insert(0, hou.hipFile.path().rsplit("/", 1)[0])
import build_rain_window_v3_h22 as baker
importlib.reload(baker)

flow_geo, imp_geo = baker.build_all_v3_setups()
baker.bake_macro_impact_atlas(imp_geo)

for name, cfg in baker.FIVE_FLOW_TIERS:
    baker.bake_seamless_flow_layer(flow_geo, name, cfg)

baker.pack_native_unity_2darray_sheets(remove_individual_slices=True)
```

导出完成后回到 Unity，点击菜单 `Tools -> VRChat Rain Window -> 刷新贴图导入与预设材质` 即可更新 `Texture2DArray` 切片与压缩配置。
