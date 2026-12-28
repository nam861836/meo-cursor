# Meo Cursor

Con mèo chạy theo chuột trên Windows 10/11. Một file exe nhỏ, không cần cài thêm gì.

Làm để dùng cá nhân, lấy ý tưởng từ [catcursor.space](https://www.catcursor.space/). Code và hình mèo ở đây là tự làm, không liên quan tới dự án gốc.

## Build và chạy

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
.\bin\MeoCursor.exe
```

Bật/tắt: `Ctrl+Alt+K`. Mọi tuỳ chọn nằm ở icon mèo cạnh đồng hồ (chuột phải).

Nếu app bị kill đột ngột và con trỏ vẫn là dấu chân: mở lại app rồi Thoát, hoặc chạy `MeoCursor.exe --restore`.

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
- `MeoCursor.exe --games out.txt`: liệt kê game tìm được.
- `MeoCursor.exe --bench <thư mục> [2d|3d|chibi]`: đo fps, CPU, RAM bằng con trỏ ảo (khoảng 20 giây).
