# Classroom

使用 Blender 5.3 打开 `Classroom.blend`。场景以米为单位，地面为 Z = 0，白板在 +Y 一侧。相机预览沿教室中央朝向白板，窗户在左，桌椅靠右。

## 白板和笔的接入点

| 对象 | 模型约定 |
| --- | --- |
| `WritingSurface` | 白板的独立单四边形网格，宽 6.04 m、高 1.71 m。原点在板面中心，局部 X 向右、Y 向上、Z 朝向教室。 |
| `Whiteboard` / `MarkerTray` | 白板和笔槽的层级根节点。边框、背板和笔槽均独立于书写网格。 |
| `WhiteboardMarker` | 笔的根节点。网格与两个定位 Empty 均随根节点移动。笔的局部 +Z 指向笔尖。 |
| `GripPoint` | 握持区的中心，继承笔的轴向，可用于跟手对齐。 |
| `PenTip` | 笔尖端面的中心，可用于检测落笔与抬笔。 |

将笔尖的世界位置变换到 `WritingSurface` 的局部坐标后，板内范围为 X ∈ [−3.02, 3.02]、Y ∈ [−0.855, 0.855]。由 `u = x / 6.04 + 0.5`、`v = y / 1.71 + 0.5` 得到从左下角起算的 UV，局部 Z 可用于计算与板面的有符号距离。以上坐标约定使用 Blender 空间，接入 Unity 时可用导入后的网格及其 UV 核对轴向。

白板左半边留作书写区域，曲面由 Unity 布置在板前偏右。桌椅各有可独立移动的根节点，同款摆件共享对应的网格。相机及渲染光源位于 `Preview lighting and camera` 集合。

## Unity 三指抓笔

1. 打开 Unity 的 `SurfaceDemo`。场景运行时会加载随项目提交的 FBX，并自动绑定 `WhiteboardMarker`、`GripPoint`、`PenTip` 和 `WritingSurface`。
2. 使用 **AR Function Lab → Build Quest APK**，沿用项目的 Android OpenXR 手部追踪配置。使用 Quest 的手部追踪模式试抓。
3. 默认抓取半径为 **7.5 cm**。同一只手的拇指、食指和中指指尖都需进入范围，三组指尖间距也需满足阈值。Inspector 中可调整抓取半径和各间距。
4. 抓起后可移出笔槽区域。三组间距各允许额外 **2 cm** 的余量。松手或丢失有效追踪超过 **0.12 秒**时，笔回到场景启动时的笔槽位置。

书写接入时，使用组件的 `IsHeld`、`HasTrackedGrip` 和 `PenTip`。持笔且握姿有效时，再检测笔尖是否接触 `WritingSurface`。

## 从笔迹生成曲面

在 `SurfaceDemo` 的公式面板打开 **Handwrite**，可用鼠标在手写区试写。写完选择 **Recognize**，结果会进入上方的公式编辑器。选 **Edit / Close** 可以用原有键盘改式子，也可以选 **Plot** 直接调用现有曲面生成器。识别时会先用现有解析器校验公式，当前曲面会保留到绘图成功。

离线识别第一版适合独立写开的一行式子，例如 `z = x² − y²` 和 `2x + y`。支持 `x`、`y`、数字、单行运算符和抬高写的小号数字上标。先写完一个字符再写下一个。复杂分数、根号和函数名目前用公式键盘输入。

### 三维白板

- 启动时会把 `WhiteboardInk` 绑定到 `WritingSurface`，配置笔模型和项目的线条材质。FBX 导入器保留网格 UV 并启用读取，白板左半部默认可写。
- 持笔时用空闲手比 **0** 切回书写（拇指和食指成圈，其余三指伸直），比 **2** 切到整笔擦除，比 **1** 切到光标模式。保持手势约 0.2 秒即可切换，之后可放下空闲手。光标模式下用笔尖轻触空间公式面板上的表达式，即可移动插入光标。
- 书写仅在有效持笔且笔尖接触板面时采样。抬笔结束该笔画。打开 **Handwrite** 时，若手写区没有墨迹，**Recognize** 会读取三维白板上的笔迹。

## 更新模型与视角边界

`SurfaceDemo` 使用 `Assets/_Project/Resources/Classroom.fbx`。修改 Blender 模型后，在 Unity 项目根目录用 Blender 后台重新导出。

```powershell
& "<Blender 可执行文件的路径>" -b --python-exit-code 1 --python Art/Classroom/export_classroom.py -- (Get-Location).Path
```

导出脚本会在 Blender 文件的 `Unity anchors` 集合维护房间边界、进场位置、公式面板和曲面的锚点。调整房间尺寸或布局时，可在脚本的 `locations` 中更新这些坐标后重新导出。静态网格按材质合并到 FBX，Blender 源模型仍可单件编辑。

Quest 启动后在教室内面向白板，左边是公式面板，右边是曲面。相机距四周内墙、地板和天花板至少留出 **24 cm**，通过平移整个 XR Origin 保持头部和手部的相对位置。桌面版使用靠近后墙的固定机位。请保留 Quest 的实体活动边界，教室边界只约束虚拟视角。