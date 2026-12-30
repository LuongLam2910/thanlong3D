# Pikachu Animation 2.5D – bản nâng cấp

## Mở xem ngay
Mở `Pikachu_Animation_Preview.html` bằng Edge hoặc Chrome. Chọn hành động để phát, kéo timeline để xem từng khung hình, đổi hướng, phát chậm 0,5× hoặc tắt lặp. File HTML độc lập, không cần mạng. Đây là bản xem thử bằng Canvas với đường pose và vùng mesh tương ứng từ mã C#; hiệu ứng hạt/ánh sáng được mô phỏng, không phải screenshot của bản WinForms.

## Chạy bản Desktop trên Windows

1. Giải nén bản ZIP vào thư mục mới, không ghi đè `thanlong3D` gốc.
2. Mở PowerShell ở thư mục chứa `build.ps1`.
3. Nếu PowerShell chặn script, chạy trong phiên hiện tại:

   ```powershell
   Set-ExecutionPolicy -Scope Process Bypass
   .\build.ps1
   .\DesktopDragon.exe
   ```

4. Chọn skin Pikachu như dự án cũ, mở bảng hành động; bấm nút chiêu/hành động hoặc giữ nút lăn chuột để tích rồi phóng điện theo con trỏ. Có thể bật Theo chuột và tương tác theo nhu cầu.

Bản ZIP này **chỉ chứa mã nguồn và tài nguyên**, không kèm `DesktopDragon.exe` cũ: hãy build lại để tạo exe từ bản sửa.

## Nội dung nâng cấp

- Giữ nguyên 5 sprite PNG trong dự án; bộ deform mesh 19×19 nút điều khiển (18×18 ô), tính biến dạng vùng tai, đuôi, chân, tay và mắt.
- Motion theo thời gian delta, nhịp bước phụ thuộc vận tốc, chuyển pose ngắn, quay hướng với độ nén, nhịp thở và chớp mắt, phản hồi drag.
- Nhảy có lấy đà, quỹ đạo cung, tiếp đất và bóng giữ nền.
- 10 Vạn Vôn: lấy điện, phóng tia phân nhánh, giảm dần; giữ con lăn dùng pha tích và duy trì phóng.
- Iron Tail: hạ thấp thân, bật lên, đuôi ánh bạc, một vòng xoay có kiểm soát, vệt chém và tiếp đất.
- Volt Tackle: nạp năng lượng, tăng tốc, vệt ảnh dư/hồ quang phía sau, hãm và dừng; không va tường đổi hướng liên tục.
- Các biểu cảm: đứng, đi, chạy, vẫy tay, xoa đầu, ngủ, ăn ketchup, giận, kéo thả.
- Tối ưu bộ nhớ: bitmap warp tái sử dụng, kích thước lưới ảnh giảm ở scale nhỏ; giải phóng khi đóng cửa sổ.
- Không đổi bộ lưu dữ liệu, mạng, các sprite rồng và cơ chế shop hiện có. Điều chỉnh preview skin Pikachu trong shop để dùng thời gian chiêu mới.
- Phiên bản này là animation 2.5D trên các pose cung cấp, không phải một rig 3D mới hoặc frame lấy từ phim.

## Kiểm thử

Trên Windows, chạy:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\qa-pikachu.ps1
```

Script build lại ứng dụng, chạy kiểm thử timeline thực tế C# và xuất PNG key pose mỗi hành động tới thư mục `qa-pikachu` cùng `QA_RESULTS.txt`.

Kiểm tra thêm bằng tay: bấm từng chiêu, thử ở 45%, 100%, 200%; giữ/thả con lăn; kéo thả; đổi hướng gần mép hai màn hình; thử ăn/ngủ/tương tác và xem CPU/FPS khi chạy đồng thời pet rồng.

**Trạng thái tại thời điểm bàn giao:** Đã kiểm thử các hàm motion và biến dạng trong bản Canvas (13 hành động × 5 keyframe, kiểm tra dữ liệu hữu hạn, alpha sprite, pha ra đòn, quỹ đạo lao đơn điệu), đã render và kiểm tra các khung hình đại diện. Môi trường thực hiện không có Windows/.NET Framework nên chưa biên dịch hoặc chạy trực tiếp WinForms; QA C# và FPS desktop cần xác nhận trên máy Windows.

## Các file nguồn sửa mới
- `PikachuMotion.cs`: timeline, rig biến dạng và sample texture.
- `PikachuPet.cs`: renderer, VFX, phối hợp chuyển động overlay.
- `ShopFittingRoomForm.cs`: hỗ trợ preview motion.
- `DesktopDragon.cs`: bổ sung chế độ QA command line.
- `PikachuAnimationQa.cs`, `qa-pikachu.ps1`: kiểm thử.
- `build.ps1`: cập nhật danh sách source.
