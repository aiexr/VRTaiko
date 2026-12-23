# VRTaiko

用 Meta Quest 的手柄当鼓棒，在 VR 里玩 [OpenTaiko](https://github.com/0auBSQ/OpenTaiko)。已在 Quest 3 上测试。

[下载 APK](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk) · [实机视频](README.md#vrtaiko) · [日本語](README-JA.md)

## 安装和更新

1. 在 Quest 上启用[开发者模式](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/)，用 USB 连接电脑，在头显里允许 USB 调试。
2. 用 [SideQuest](https://sidequestvr.com/setup-howto) 安装 `VRTaiko.apk`。如果使用 adb，在下载目录里运行 `adb install -r VRTaiko.apk`。
3. 打开应用库，在「未知来源」中启动 **VRTaiko**。

更新时直接覆盖安装新版 APK。**卸载游戏或清除应用数据会删除歌曲、成绩和设置。** 如果提示签名不匹配，请改用与原版本签名相同的 APK。

## 开始游戏

面朝想要演奏的方向，按 **Y** 回正。按 **X** 调整鼓的高度、距离和鼓棒角度。进入 **Play** 选择歌曲和难度。红色音符（咚）敲鼓面，蓝色音符（咔）敲鼓边。

- 在标题画面关闭 **Arcade mode**，可以选择让音符从远处迎面而来，或从右向左移动。
- 按左手柄的菜单键调整音符滚动速度。
- 选择 **Practice**，可以边听边选起点，并把播放速度调到原速的 50% 至 150%。

## 添加歌曲

首次启动后，用 USB 将 OpenTaiko 的 `Songs` 文件夹复制到头显的 `Android/data/dev.opentaiko.quest/files/` 目录。保留原有的文件夹结构，让 `.tja` 谱面、音频和封面放在一起。复制完成后选择 **Settings → Reload songs**。

要导入 osu!taiko 谱面，在 **Settings** 里选择 **Import .osz** 或 **Import osu! folder**。osu!standard 谱面转换仍是实验功能。

## 许可

再发布时请保留许可声明，并遵守各个库的分发条款。自行添加的歌曲和图片受各自的授权条款约束。

[MIT 许可证](LICENSE) · [第三方许可和贡献者](THIRD_PARTY_NOTICES.md) · [FFmpeg 源码（LGPL 2.1 或更高版本）](https://github.com/aiexr/VRTaiko/releases/latest/download/FFmpeg-source.zip) · [OpenTaiko 中文说明](https://github.com/0auBSQ/OpenTaiko/blob/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/README-ZH.md)
