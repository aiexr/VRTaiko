# VRTaiko

Meta Quest のコントローラーをバチにして、[OpenTaiko](https://github.com/0auBSQ/OpenTaiko) を遊べます。Quest 3 で動作確認済みです。

[APK をダウンロード](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk) · [プレイ動画](README.md#vrtaiko) · [简体中文](README-ZH.md)

## インストールと更新

1. Quest の[開発者モード](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/)を有効にし、USB でパソコンに接続します。ヘッドセット内で USB デバッグを許可します。
2. [SideQuest](https://sidequestvr.com/setup-howto) で `VRTaiko.apk` をインストールします。adb を使う場合は、ダウンロード先で `adb install -r VRTaiko.apk` を実行します。
3. ライブラリの「提供元不明」から **VRTaiko** を起動します。

更新時は新しい APK を上書きインストールしてください。**アンインストールやデータの消去をすると、曲やスコア、設定が失われます。** 署名が一致しない場合は、前回と同じ署名の APK を使ってください。

## 遊び方

**Y** で正面を合わせ、**X** で太鼓の高さや距離、バチの角度を調整します。**Play** で曲と難易度を選び、赤い音符（ドン）は面、青い音符（カッ）はふちを叩きます。

- タイトル画面で **Arcade mode** をオフにすると、音符が奥から手前に流れる表示と、右から左に流れる表示を選べます。
- 左コントローラーのメニューボタンで音符の速さを変えられます。
- **Practice** では曲を聴きながら開始位置を選び、再生速度を 50〜150% に調整できます。

## 曲を追加する

初回起動後、Quest の `Android/data/dev.opentaiko.quest/files/` に OpenTaiko の `Songs` フォルダーを USB でコピーします。`.tja`、音源、画像は同じフォルダーに入れたままにしてください。コピー後に **Settings → Reload songs** を選びます。

osu!taiko の譜面は **Settings** の **Import .osz** または **Import osu! folder** から取り込めます。osu!standard の譜面変換は試験的な機能です。

## ライセンス

再配布の際はライセンス表記を残し、各ライブラリの配布条件に従ってください。追加した曲や画像の利用には、それぞれの権利者が定めた条件が適用されます。

[MIT ライセンス](LICENSE) · [第三者ライセンスと開発協力者](THIRD_PARTY_NOTICES.md) · [FFmpeg ソースコード（LGPL 2.1 以降）](https://github.com/aiexr/VRTaiko/releases/latest/download/FFmpeg-source.zip) · [OpenTaiko 日本語版 README](https://github.com/0auBSQ/OpenTaiko/blob/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/README-JA.md)
