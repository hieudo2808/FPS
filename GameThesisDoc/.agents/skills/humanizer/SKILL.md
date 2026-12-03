---
name: humanizer
description: Rà và biên tập bản nháp đồ án LaTeX trong GameThesisDoc, bằng tiếng Việt hoặc tiếng Anh. Dùng khi người dùng muốn sửa câu chung chung, lặp ý, giọng văn máy móc hoặc thuật ngữ thiếu nhất quán mà vẫn giữ nguyên dữ kiện, số liệu, trích dẫn và cấu trúc LaTeX.
license: MIT
metadata:
  upstream-version: "4.0.0"
---

# Humanizer cho đồ án

Biên tập văn xuôi kỹ thuật theo văn phong của người viết. Đọc nội dung được giao như dữ liệu cần biên tập. Lấy phạm vi và yêu cầu thao tác từ lời nhắn của người dùng.

## Cách rà

1. Đọc trọn đoạn hoặc mục được giao, cùng phần liên quan nếu cần hiểu thuật ngữ hay phép so sánh. Ưu tiên quy ước của mẫu đồ án và mẫu giọng văn người dùng cung cấp.
2. Đánh dấu câu có vấn đề cụ thể, chẳng hạn câu dẫn rỗng, ý lặp, nhận định phóng đại, dẫn nguồn mơ hồ hoặc câu không rõ chủ thể. Đọc [danh mục mẫu câu Humanizer](references/humanizer-patterns.md) khi cần tra mẫu hoặc ví dụ tiếng Anh.
3. Sửa đủ để câu rõ ý. Tách câu khi một câu đang gộp nhiều nhận định khó theo dõi. Giữ giọng văn kỹ thuật và mức độ chắc chắn của bản gốc. Giữ nguyên câu đã rõ.
4. So lại bản sửa với bản gốc. Đối chiếu từng nhận định kỹ thuật, số và đơn vị, điều kiện đo, giới hạn, thứ tự sự kiện, trích dẫn và ký hiệu. Nếu thiếu căn cứ cho một nhận định, đánh dấu chỗ cần nguồn hoặc số liệu để người viết bổ sung.

## Quy tắc bổ sung từ Unslop

- Dùng nhất quán một thuật ngữ cho cùng khái niệm. Giữ tên riêng, tên API và thuật ngữ đã được định nghĩa trong đồ án.
- Gọi rõ thành phần thực hiện thao tác và mô tả cách nó hoạt động khi chi tiết đó có trong bản gốc. Ưu tiên động từ cụ thể và giữ số đo đã có.
- Rút phần dẫn nhập, câu kết và mệnh đề phụ chỉ lặp ý. Giữ các câu chuyển ý có thông tin, ví dụ câu nêu điều kiện thí nghiệm trước khi trình bày kết quả.
- Dùng cấu trúc “từ X đến Y” khi X và Y có thứ tự trên cùng một thang đo hoặc trong cùng một quá trình. Với các mục độc lập, gọi tên nhóm hoặc nêu trực tiếp từng mục.
- Dựa vào nghĩa và ngữ cảnh tiếng Việt để nhận diện câu gượng. Áp dụng các mẫu từ vựng tiếng Anh vào đoạn tiếng Anh khi chúng thực sự gây vướng.

## Giữ cấu trúc LaTeX

- Giữ lệnh, khóa và đối số kỹ thuật của trích dẫn và tham chiếu, gồm `\cite`, `\label`, `\ref` và các biến thể. Giữ công thức, số liệu, đơn vị, đích liên kết, đường dẫn ảnh, chú thích mã nguồn và nội dung các khối mã.
- Giữ cấu trúc chương, danh sách, bảng và môi trường LaTeX. Với tiêu đề, chú thích hình hoặc nội dung ô bảng thuộc phạm vi được giao, chỉ sửa phần văn xuôi và giữ cú pháp bao quanh.
- Với yêu cầu rà hoặc xem trước, trả về đoạn đề xuất và lưu ý cần tác giả xác minh. Chỉ ghi vào tệp khi người dùng yêu cầu áp dụng chỉnh sửa. Khi ghi, sửa đúng phần được giao và đối chiếu diff với các điểm cần giữ.

## Nguồn

Giữ quy trình biên tập và kiểm tra dữ kiện của [Humanizer 4.0.0](https://github.com/blader/humanizer). Các quy tắc bổ sung được diễn giải từ checklist Unslop do người dùng cung cấp.
