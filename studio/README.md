# Phòng thu âm tiếng Việt • By Long Ngo

Bản thử nghiệm cho Windows x64. WinForms điều phối tác vụ, C++ xử lý mức đỉnh và làm mượt hai đầu mỗi lượt, Python gọi VieNeu Turbo ONNX INT8 trên CPU. TypeScript hỗ trợ soạn lời thoại tùy chọn. Không yêu cầu GPU, máy chủ web hoặc Node khi đọc.

## Khi Chrome chặn tải xuống

Dừng tải và ghi lại tên tệp cùng cảnh báo trong `chrome://downloads`. Giữ nguyên Duyệt web an toàn và Windows Defender. Nếu Chrome đề nghị kiểm tra tệp đáng nghi, có thể dùng chức năng đó theo [hướng dẫn Google](https://support.google.com/chrome/answer/6261569?hl=vi). Không chạy tệp bị chặn.

Trên [trang cài đặt](https://base27-cvnss.github.io/phongthuam/#cai-dat), mở **Kiểm tra SHA-256**. Đối chiếu kết quả PowerShell trong thư mục tải xuống trước khi mở tệp.

    Get-FileHash .\PhongThuAm-Setup-x64.exe -Algorithm SHA256

Nếu mã khác nhau, hãy xóa tệp. Mã trùng chỉ xác nhận nội dung khớp. Bộ cài chưa ký số. Quy trình Website quét bằng ClamAV cả bộ cài lẫn các tệp đầu vào trước khi xuất bản.

## Chạy trên PC

1. Tải bộ cài Windows x64 trực tiếp từ trang dự án. Dùng Windows 10 từ 1903 hoặc Windows 11 x64, với .NET Framework 4.8 tích hợp. Bộ cài chứa sẵn Python, thư viện và mô hình. Không cần tài khoản, không yêu cầu cài công cụ lập trình.
2. Chỉ tiếp tục khi không có cảnh báo và đã kiểm tra tệp. Đọc điều khoản, chọn Install. Giữ tùy chọn mở ứng dụng rồi bấm Finish. Lần sau dùng biểu tượng trên màn hình hoặc menu Start. Gỡ qua mục ứng dụng đã cài của Windows.
3. Chọn giọng cho từng vai. Dòng không có tiền tố dùng vai 1. Muốn nhân bản, chọn WAV 3–8 giây sạch, một người nói, xác nhận quyền sử dụng. Chỉ dùng giọng đã được cho phép. Mẫu không được lưu vào hồ sơ giọng.
4. Nhập văn bản hoặc mở PDF có lớp chữ, kiểm tra dấu và thứ tự cột. Mỗi dòng tạo một lượt. Chọn tên tệp mới để xuất WAV mono PCM16 48 kHz có nhãn AI kèm SRT. Mốc thời gian theo lượt, đoạn quá dài sẽ được chia nhỏ.

    @1 Chào mừng bạn đến với Phòng thu âm.
    @2 Hôm nay mình cùng nghe một câu chuyện ở Bến Tre nhé!

## Biên dịch

Trong x64 Native Tools Command Prompt của Visual Studio 2022 với SDK .NET 8, từ thư mục studio chạy lần lượt

    cl /std:c++17 /O1 /MT /LD mixer.cpp /link /OUT:mixer.dll
    dotnet publish Studio.csproj -c Release -r win-x64 --self-contained false -o ../publish
    copy ..\publish\PhongThuAm.* .
    setup.cmd

Kiểm thử nhanh bằng python test.py sau khi biên dịch DLL. Kiểm thử có mô hình dùng env\Scripts\python -I -X utf8 test.py --real. Không đưa models, env hoặc bản thu lên Git.

## Soạn kịch bản bằng Microsoft BitNet.cpp

Cài riêng [BitNet](https://github.com/microsoft/BitNet), kích hoạt môi trường của nó và chuẩn bị GGUF tương thích. Với Node 24, chạy ví dụ sau trong studio, thay đường dẫn cho đúng máy.

    node bitnet.ts C:\BitNet C:\BitNet\model.gguf ytuong.txt kichban.txt

Công cụ gọi run_inference.py, giữ các dòng có tiền tố vai. Xem lại bản nháp rồi mở TXT trong phòng thu. Nội dung đầu vào xuất hiện trong tham số tiến trình cục bộ. Chưa đánh giá độ chính xác tiếng Việt của từng GGUF. BitNet chỉ soạn chữ. Giọng dùng mô hình INT8 có sẵn, không chuyển trọng số âm thanh sang 1 bit.

## Giới hạn và dung lượng

Bộ cài ngoại tuyến kèm VieNeu Turbo INT8 và MOSS. Không gói React, máy chủ API, CUDA, PyTorch, Kokoro hay Supertonic. Thư mục src giữ mã lõi gốc, kể cả một số nhánh mã không được gọi. Bản ZIP trong quy trình Studio Windows CPU dành cho lập trình viên. Muốn đo dung lượng thực tế, mở PowerShell tại thư mục đã cài và chạy

    (Get-ChildItem -Recurse -File | Measure-Object Length -Sum).Sum / 1MB

Chưa có số đo đối chứng hoặc đánh giá nghe mù. 48 kHz là tần số lấy mẫu. CPU cũ cần thử nghe INT8 để phát hiện méo. Mỗi lần xuất nạp lại mô hình. Dừng cưỡng bức có thể để lại tệp tạm. Chưa có OCR, ghi micro, MP3, căn theo SRT đầu vào, sửa riêng câu, thư viện lịch sử, API và bộ chọn nhiều mô hình của CIT. Bản thử chưa ký số. Không tắt bảo vệ Windows.

Mã mới trong studio do Long Ngo phát hành theo MIT. CIT Voice Studio và VieNeu trong cây nguồn gốc giữ Apache-2.0 và ghi công tương ứng. Xem LICENSE và THIRD-PARTY-NOTICES.md ở thư mục cha. Mô hình và thư viện phụ thuộc theo điều kiện riêng.
