# Meo Cursor

[Tiếng Việt](#tiếng-việt)

A cat that follows your mouse on Windows 10/11. One small exe, nothing else to install.

![The cat turns to follow the mouse, taps on click, rolls on scroll, hangs on drag, purrs when stroked and gets dizzy when shaken](docs/demo.gif)

Three styles: 2D, 3D and chibi.

![The three styles side by side, playing with a ball of yarn and licking a paw](docs/styles.gif)

Made for personal use, inspired by [catcursor.space](https://www.catcursor.space/). The code and the cat art here are original, and this project is not affiliated with catcursor.space.

## Download

**[Download MeoCursor.exe](https://github.com/nam861836/meo-cursor/releases/latest/download/MeoCursor.exe)** and open it. There is nothing to install (Windows 10 version 1903 or later, or Windows 11).

The exe is not signed, so Windows may show "Windows protected your PC" the first time: click **More info**, then **Run anyway**. GitHub builds it from the code here (see [release.yml](.github/workflows/release.yml)), or you can build it yourself.

Turn the cat on or off with `Ctrl+Alt+K`. All options are in the cat icon next to the clock (right-click), in English or Vietnamese (`Language`).

If the app gets killed and the pointer is still a paw print, open the app again and exit it, or run `MeoCursor.exe --restore`.

## Build it yourself

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
.\bin\MeoCursor.exe
```

To publish a new version, push a tag: `git tag v1.1`, then `git push origin v1.1`.

## How it works

- `SystemCursors.cs`: swaps the real Windows pointers (arrow, hand, busy) for a paw print or a dot. The hardware still draws them, so the click point has no lag.
- `Overlay.cs`: a transparent, click-through window drawn in step with VSync (`DwmFlush`), dropping to 60-72 fps when the cat sits still or sleeps. It reads the mouse through Raw Input, with no hooks.
- `Cat.cs`: the simulation. Each state is a target pose and the current pose eases toward it, so every change of state is smooth.
- `Cat3D.cs`: the 3D version, rendered on the CPU from round shapes that blend into each other (no GPU, which keeps RAM use low). It shares its motion with the 2D version.
- `GameFinder.cs`: finds installed games (Riot, Steam, Epic, Ubisoft, GOG, EA, HoYoPlay, and any Unity/Unreal game) from the registry and files on disk.
- `GameWatch.cs`, `GamePopup.cs`: when a game opens, the app exits by itself and shows a short notice. It only looks at the names of running programs and never opens a handle to the game.
- `TouchPad.cs`: reads two-finger scrolling from the touchpad, which does not go through the mouse wheel path.
- `CatArt.cs`: draws the cat as vectors. To add a new cat, add one line to `Skin.All`.

## Dev tools

- `MeoCursor.exe --sheet out.png [2d|3d|chibi]`: export an image of every pose.
- `MeoCursor.exe --icon src\app.ico`: redraw the app icon (rebuild to apply it).
- `MeoCursor.exe --gif docs`: render the animations in this README again.
- `MeoCursor.exe --games out.txt`: list the games it found.
- `MeoCursor.exe --bench <folder> [2d|3d|chibi]`: measure fps, CPU and RAM with a virtual pointer (about 20 seconds).

---

# Tiếng Việt

Con mèo chạy theo chuột trên Windows 10/11. Một file exe nhỏ, không cần cài thêm gì.

Làm để dùng cá nhân, lấy ý tưởng từ [catcursor.space](https://www.catcursor.space/). Code và hình mèo ở đây là tự làm, không liên quan tới dự án gốc.

## Tải về

**[Tải MeoCursor.exe](https://github.com/nam861836/meo-cursor/releases/latest/download/MeoCursor.exe)** rồi mở lên là dùng, không cần cài gì (Windows 10 từ bản 1903, hoặc Windows 11).

File exe chưa có chữ ký số nên lần đầu mở Windows có thể hiện "Windows protected your PC": bấm **More info** rồi **Run anyway**. File này do GitHub tự build từ code ở đây (xem [release.yml](.github/workflows/release.yml)), hoặc bạn có thể tự build.

Bật/tắt mèo: `Ctrl+Alt+K`. Mọi tuỳ chọn nằm ở icon mèo cạnh đồng hồ (chuột phải), có tiếng Việt và tiếng Anh (mục `Ngôn ngữ`).

Nếu app bị kill đột ngột và con trỏ vẫn là dấu chân: mở lại app rồi Thoát, hoặc chạy `MeoCursor.exe --restore`.

## Tự build

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
.\bin\MeoCursor.exe
```

Ra bản mới: đẩy một tag lên, `git tag v1.1` rồi `git push origin v1.1`.

## Cách hoạt động

- `SystemCursors.cs`: đổi con trỏ thật (mũi tên, bàn tay, đang load) của Windows thành dấu chân / chấm. Phần cứng vẫn vẽ nó nên điểm click không bị trễ.
- `Overlay.cs`: cửa sổ trong suốt, click xuyên qua, vẽ theo nhịp VSync (`DwmFlush`); còn 60-72 fps khi mèo ngồi yên hoặc ngủ. Đọc chuột bằng Raw Input, không dùng hook.
- `Cat.cs`: mô phỏng. Mỗi trạng thái là một tư thế đích, tư thế hiện tại trượt dần về đó nên chuyển trạng thái lúc nào cũng mượt.
- `Cat3D.cs`: bản 3D, tự dựng bằng CPU từ các khối tròn hoà vào nhau (không dùng GPU nên nhẹ RAM). Dùng chung chuyển động với bản 2D.
- `GameFinder.cs`: tự tìm game đã cài (Riot, Steam, Epic, Ubisoft, GOG, EA, HoYoPlay, và game Unity/Unreal bất kỳ) từ registry và file trên ổ đĩa.
- `GameWatch.cs`, `GamePopup.cs`: thấy game mở (chỉ qua tên chương trình đang chạy, không mở handle vào game) thì app tự thoát và báo một câu.
- `TouchPad.cs`: đọc cuộn hai ngón từ touchpad, vì nó không đi qua đường bánh xe chuột.
- `CatArt.cs`: vẽ mèo bằng vector. Thêm mèo mới = thêm một dòng vào `Skin.All`.

## Công cụ dev

- `MeoCursor.exe --sheet out.png [2d|3d|chibi]`: xuất ảnh mọi tư thế.
- `MeoCursor.exe --icon src\app.ico`: vẽ lại icon của app (build lại để áp dụng).
- `MeoCursor.exe --gif docs`: xuất lại các ảnh động trong README này.
- `MeoCursor.exe --games out.txt`: liệt kê game tìm được.
- `MeoCursor.exe --bench <thư mục> [2d|3d|chibi]`: đo fps, CPU, RAM bằng con trỏ ảo (khoảng 20 giây).
