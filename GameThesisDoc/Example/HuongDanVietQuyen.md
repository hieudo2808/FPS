# HuongDanVietQuyen.pdf

- Số trang: 44

## Mục lục (Bookmarks)
- GIỚI THIỆU ĐỀ TÀI (tr. 12)
  - Đặt vấn đề (tr. 12)
  - Mục tiêu đề tài (tr. 13)
  - Phạm vi và đối tượng người chơi (tr. 13)
  - Định hướng giải pháp (tr. 14)
  - Bố cục đồ án (tr. 14)
- KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU (tr. 16)
  - Khảo sát hiện trạng (tr. 16)
  - Mục đích của trò chơi (tr. 16)
  - Định hướng sử dụng (tr. 16)
  - Cơ sở của định hướng sử dụng (tr. 17)
- CÔNG NGHỆ SỬ DỤNG (tr. 18)
- THIẾT KẾ TRÒ CHƠI (tr. 19)
  - Tổng quan trò chơi (tr. 19)
  - Lối chơi (tr. 19)
  - Cơ chế của trò chơi (tr. 22)
    - Luật (tr. 22)
    - Mô hình thế giới (tr. 22)
    - Các hành động của nhân vật (tr. 22)
    - Luồng màn hình (tr. 23)
    - Các tùy chọn trò chơi (tr. 23)
    - Phản hồi cho người chơi (tr. 23)
  - Điều khiển (tr. 23)
  - Cốt truyện (tr. 24)
  - Thế giới game (tr. 24)
  - Nhân vật và kẻ địch (tr. 24)
  - Màn chơi (tr. 24)
  - UI (tr. 26)
- THỰC NGHIỆM VÀ ĐÁNH GIÁ (tr. 28)
  - Tổng quan kỹ thuật (tr. 28)
  - Thiết kế kiến trúc (tr. 28)
    - Lựa chọn kiến trúc phần mềm (tr. 28)
    - Thiết kế tổng quan (tr. 28)
    - Thiết kế chi tiết gói (tr. 29)
  - Thiết kế chi tiết (tr. 30)
    - Thiết kế lớp (tr. 30)
    - Thiết kế cơ sở dữ liệu (tr. 30)
  - Xây dựng ứng dụng (tr. 30)
    - Thư viện và công cụ sử dụng (tr. 30)
    - Kết quả đạt được (tr. 31)
  - Sản phẩm (tr. 31)
  - Kiểm thử (tr. 31)
  - Triển khai (tr. 32)
- CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT (tr. 33)
- KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN (tr. 34)
  - Kết luận (tr. 34)
  - Hướng phát triển (tr. 34)
- TÀI LIỆU THAM KHẢO (tr. 37)
- PHỤ LỤC (tr. 39)
- HƯỚNG DẪN VIẾT ĐỒ ÁN TỐT NGHIỆP (tr. 39)
  - Ngành học (tr. 40)
  - Đánh dấu (bullet) và đánh số (numering) (tr. 40)
  - Cách thêm bảng (tr. 41)
  - Chèn hình ảnh (tr. 41)
  - Tài liệu tham khảo (tr. 41)
  - Cách viết phương trình và công thức toán học (tr. 42)
  - Qui cách đóng quyển (tr. 42)
- ĐẶC TẢ USE CASE (tr. 44)
  - Đặc tả use case ``Thống kê tình hình mượn sách'' (tr. 44)
  - Máy trạng thái của nhân vật "Thỏ" (tr. 44)

---

<!-- Page 1 -->
## Trang 1

ĐẠI HỌC BÁCH KHOA HÀ NỘI
ĐỒÁN TỐT NGHIỆP
Thiết kếxây dựng công nghệthực tếảo và ứng dụng
NGUYỄN VĂN A
nguyenvanabc@sis.hust.edu.vn
Chương trình đào tạo: Việt-Nhật (IT-E6)
Giảng viên hướng dẫn:
PGS. TS. Phạm Văn ABC
Chữkí GVHD
Khoa:
Kỹthuật máy tính
Trường:
Công nghệThông tin và Truyền thông
HÀ NỘI, 06/2022

<!-- Page 2 -->
## Trang 2

LỜI CẢM ƠN
Lời cảm ơn của sinh viên (SV) tới người yêu, gia đình, bạn bè, thầy cô, và chính
bản thân mình vì đã chăm chỉvà quyết tâm thực hiện ĐATN đểđạt kết quảtốt nhất,
nên viết phần cảm ơn ngắn gọn, tránh dùng các từsáo rỗng, giới hạn trong khoảng
100-150 từ.

<!-- Page 3 -->
## Trang 3

TÓM TẮT NỘI DUNG ĐỒÁN
Sinh viên viết tóm tắt ĐATN của mình trong mục này, với 200 đến 350 từ. Theo
trình tự, các nội dung tóm tắt cần có: (i) Giới thiệu vấn đề(tại sao có vấn đềđó,
hiện tại được giải quyết chưa, có những hướng tiếp cận nào, các hướng này giải
quyết như thếnào, hạn chếlà gì), (ii) Hướng tiếp cận sinh viên lựa chọn là gì, vì
sao chọn hướng đó, (iii) Tổng quan giải pháp của sinh viên theo hướng tiếp cận
đã chọn, và (iv) Đóng góp chính của ĐATN là gì, kết quảđạt được sau cùng là gì.
Sinh viên cần viết thành đoạn văn, không được viết ý hoặc gạch đầu dòng.
Sinh viên thực hiện
(Ký và ghi rõ họtên)

<!-- Page 4 -->
## Trang 4

ABSTRACT
Mục này khuyến khích sinh viên viết lại mục “Tóm tắt” đồán tốt nghiệp ởtrang
trước bằng tiếng Anh. Phần này phải có đầy đủcác nội dung như trong phần tóm
tắt bằng tiếng Việt. Sinh viên không nhất thiết phải trình bày mục này.
Nhưng nếu lựa chọn trình bày, sinh viên cần đảm bảo câu từvà ngữpháp chuẩn
tắc, nếu không sẽcó tác dụng ngược, gây phản cảm.

<!-- Page 5 -->
## Trang 5

MỤC LỤC
CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI.........................................................
1
1.1 Đặt vấn đề............................................................................................
1
1.2 Mục tiêu đềtài .....................................................................................
2
1.3 Phạm vi và đối tượng người chơi ............................................................
2
1.4 Định hướng giải pháp............................................................................
3
1.5 Bốcục đồán ........................................................................................
3
CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU.............................
5
2.1 Khảo sát hiện trạng...............................................................................
5
2.2 Mục đích của trò chơi............................................................................
5
2.3 Định hướng sửdụng..............................................................................
5
2.4 Cơ sởcủa định hướng sửdụng ...............................................................
6
CHƯƠNG 3. CÔNG NGHỆSỬDỤNG....................................................
7
CHƯƠNG 4. THIẾT KẾTRÒ CHƠI ......................................................
8
4.1 Tổng quan trò chơi................................................................................
8
4.2 Lối chơi ...............................................................................................
8
4.3 Cơ chếcủa trò chơi ............................................................................... 11
4.3.1 Luật.......................................................................................... 11
4.3.2 Mô hình thếgiới ........................................................................ 11
4.3.3 Các hành động của nhân vật........................................................ 11
4.3.4 Luồng màn hình......................................................................... 12
4.3.5 Các tùy chọn trò chơi.................................................................. 12
4.3.6 Phản hồi cho người chơi.............................................................. 12
4.4 Điều khiển ........................................................................................... 12
4.5 Cốt truyện............................................................................................ 13

<!-- Page 6 -->
## Trang 6

4.6 Thếgiới game ...................................................................................... 13
4.7 Nhân vật và kẻđịch............................................................................... 13
4.8 Màn chơi ............................................................................................. 13
4.9 UI ....................................................................................................... 15
CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ ....................................... 17
5.1 Tổng quan kỹthuật ............................................................................... 17
5.2 Thiết kếkiến trúc.................................................................................. 17
5.2.1 Lựa chọn kiến trúc phần mềm ..................................................... 17
5.2.2 Thiết kếtổng quan...................................................................... 17
5.2.3 Thiết kếchi tiết gói .................................................................... 18
5.3 Thiết kếchi tiết..................................................................................... 19
5.3.1 Thiết kếlớp ............................................................................... 19
5.3.2 Thiết kếcơ sởdữliệu ................................................................. 19
5.4 Xây dựng ứng dụng............................................................................... 19
5.4.1 Thư viện và công cụsửdụng....................................................... 19
5.4.2 Kết quảđạt được ........................................................................ 20
5.5 Sản phẩm............................................................................................. 20
5.6 Kiểm thử.............................................................................................. 20
5.7 Triển khai ............................................................................................ 21
CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT...................... 22
CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN ............................. 23
7.1 Kết luận............................................................................................... 23
7.2 Hướng phát triển................................................................................... 23
TÀI LIỆU THAM KHẢO......................................................................... 26
PHỤLỤC................................................................................................. 28
ii

<!-- Page 7 -->
## Trang 7

A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP ....................................... 28
A.1 Ngành học........................................................................................... 29
A.2 Đánh dấu (bullet) và đánh số(numering) ............................................... 29
A.3 Cách thêm bảng................................................................................... 30
A.4 Chèn hình ảnh ..................................................................................... 30
A.5 Tài liệu tham khảo ............................................................................... 30
A.6 Cách viết phương trình và công thức toán học......................................... 31
A.7 Qui cách đóng quyển............................................................................ 31
B. ĐẶC TẢUSE CASE............................................................................ 33
B.1 Đặc tảuse case “Thống kê tình hình mượn sách” .................................... 33
B.2 Máy trạng thái của nhân vật "Thỏ"......................................................... 33

<!-- Page 8 -->
## Trang 8



<!-- Page 9 -->
## Trang 9

DANH MỤC HÌNH VẼ
Hình 4.1
Good Gameflow Chart . . . . . . . . . . . . . . . . . . . . . . 10
Hình 4.2
Bad Gameflow Chart . . . . . . . . . . . . . . . . . . . . . . . 11
Hình 4.3
Image from CrunchTime Games Inc’s Shred Nebula document 12
Hình 4.4
Example level design . . . . . . . . . . . . . . . . . . . . . . . 15
Hình 4.5
HUD example . . . . . . . . . . . . . . . . . . . . . . . . . . . 16
Hình 5.1
Ví dụbiểu đồphụthuộc gói . . . . . . . . . . . . . . . . . . . 18
Hình 5.2
Ví dụthiết kếgói . . . . . . . . . . . . . . . . . . . . . . . . . 19
Hình A.1
Internet vạn vật . . . . . . . . . . . . . . . . . . . . . . . . . . 30
Hình A.2
Qui cách đóng quyển đồán . . . . . . . . . . . . . . . . . . . . 32
Hình A.3
Qui cách đóng quyển đồán . . . . . . . . . . . . . . . . . . . . 32
v

<!-- Page 10 -->
## Trang 10

DANH MỤC BẢNG BIỂU
Bảng 5.1
Danh sách thư viện và công cụsửdụng . . . . . . . . . . . . . 20
Bảng A.1
Table to test captions and labels. . . . . . . . . . . . . . . . . . 30
vi

<!-- Page 11 -->
## Trang 11

DANH MỤC THUẬT NGỮVÀ TỪVIẾT TẮT
Thuật ngữ
Ý nghĩa
API
Giao diện lập trình ứng dụng
(Application Programming Interface)
EUD
Phát triển ứng dụng người dùng
cuối(End-User Development)
GWT
Công cụlập trình Javascript bằng Java
của Google (Google Web Toolkit)
HTML
Ngôn ngữđánh dấu siêu văn bản
(HyperText Markup Language)
IaaS
Dịch vụhạtầng
vii

<!-- Page 12 -->
## Trang 12

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
Lưu ý: Trước khi viết ĐATN, sinh viên cần đọc kỹhướng dẫn và quy định
chi tiết vềcách viết ĐATN trong Phụlục A. Sinh viên tuân theo mẫu tài liệu này
đểviết báo cáo đồán tốt nghiệp, vì tài liệu này đã được căn chỉnh, chỉnh sửa theo
đúng chuẩn báo cáo kỹthuật đồán tốt nghiệp (ISO 7144:1986). Sinh viên viết trực
tiếp vào file này, chỉchỉnh sửa nội dung, và không viết trên file mới.
Khi đóng quyển ĐATN, sinh viên cần lưu ý tuân thủhướng dẫn ởphụlục A.9
SV cần đặc biệt lưu ý cách hành văn. Mỗi đoạn văn không được quá dài và
cần có ý tứrõ ràng, bao gồm duy nhất một ý chính và các ý phân tích bổtrợđểlàm
rõ hơn ý chính. Các câu văn trong đoạn phải đầy đủchủngữvịngữ, cùng hướng
đến chủđềchung. Câu sau phải liên kết với câu trước, đoạn sau liên kết với đoạn
trước. Trong văn phong khoa học, sinh viên không được dùng từtrong văn nói,
không dùng các từphóng đại, thái quá, các từthiếu khách quan, thiên vềcảm xúc,
vềquan điểm cá nhân như “tuyệt vời”, “cực hay”, “cực kỳhữu ích”, v.v. Các câu
văn cần được tối ưu hóa, đảm bảo rất khó đểthểthêm hoặc bớt đi được dù chỉmột
từ. Cách diễn đạt cần ngắn gọn, súc tích, không dài dòng.
Mẫu ĐATN này được thiết kếphù hợp nhất với đa sốcác đềtài xây dựng phần
mềm ứng dụng. Với các dạng đềtài khác (giải pháp, nghiên cứu, phần mềm đặc
thù, v.v.), sinh viên dựa trên cấu trúc và hướng dẫn của báo cáo này đểđềxuất và
trao đổi với giáo viên hướng dẫn đểthiết kếkhung báo cáo đồán cho phù hợp. Sinh
viên lưu ý trong mọi trường hợp, SV luôn phải sửdụng định dạng báo cáo này,
và phải đọc kỹtoàn bộcác hướng dẫn từđầu tới cuối. Các hướng dẫn không
chỉáp dụng riêng cho đềtài ứng dụng, mà còn phù hợp với các dạng đềtài khác.
Ngoài ra, trong mẫu ĐATN này đã được tích hợp một sốhướng dẫn dành riêng cho
đềtài nghiên cứu.
Chương 1 có độdài từ3 đến 6 trang với các nội dung sau đây
1.1
Đặt vấn đề
Khi đặt vấn đề, sinh viên cần làm nổi bật mức độcấp thiết, tầm quan trọng
và/hoặc quy mô của bài toán của mình.
Gợi ý cách trình bày cho sinh viên: Xuất phát từtình hình thực tếgì, dẫn đến
vấn đềhoặc bài toán gì. Vấn đềhoặc bài toán đó, nếu được giải quyết, đem lại lợi
ích gì, cho những ai, còn có thểđược áp dụng vào các lĩnh vực khác nữa không.
Sinh viên cần lưu ý phần này chỉtrình bày vấn đề, tuyệt đối không trình bày giải
pháp.
1

<!-- Page 13 -->
## Trang 13

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
1.2
Mục tiêu đềtài
Sinh viên trước tiên cần trình bày tổng quan vềcác sản phẩm hiện tại/vềnhu cầu
của người dùng (đối với đềtài ứng dụng). Tiếp đến, sinh viên tiến hành so sánh và
đánh giá tổng quan các sản phẩm/nghiên cứu này.
Dựa trên các phân tích và đánh giá ởtrên, sinh viên khái quát lại các hạn chế
hiện tại đang gặp phải. Trên cơ sởđó, sinh viên sẽhướng tới giải quyết vấn đềcụ
thểgì, khắc phục hạn chếgì, phát triển phần mềm có các chức năng chính gì, tạo
nên đột phá gì, v.v.
Trong phần này, sinh viên lưu ý chỉtrình bày tổng quan, không đi vào chi tiết
của vấn đềhoặc giải pháp. Nội dung chi tiết sẽđược trình bày trong các chương
tiếp theo, đặc biệt là trong Chương 5.
Sinh viên lưu ý không giải thích hoặc phân tích chi tiết công nghệ/thuật toán
trong phần này. Sinh viên chỉcần nêu tên định hướng công nghệ/thuật toán, mô tả
ngắn gọn trong một đến hai câu và giải thích nhanh lý do lựa chọn.
1.3
Phạm vi và đối tượng người chơi
Vềphạm vi (scope) và đối tượng người chơi hướng đến (target audiences), đối
với đềtài trò chơi, sinh viên cần chỉra được trò chơi của mình hướng đến đối
tượng người chơi như thếnào. Ví dụ, giữa một trò chơi dạy vềsinh học cho một
đứa trẻmầm non và một trò chơi tương tựdành cho sinh viên đại học có sựkhác
biệt to lớn.
Who will play it? This is no ordinary section, so don’t settle for a simple “for
children” description, for example. There are endless ways to "classify" gamers,
and you must explore this. Comment on how it will appeal to each category and try
not to leave anyone out; they might share little in common with your product, but
they still share something.
For example Right: Turret Defense will appeal to male gamers of ages 15 – 25
who typically play FPS and RTS PC titles. In particular, fans of Sci-Fi themed
games, movies, and books will be immediately attracted to Turret Defense’s space
adventure setting and theme. Turret Defense will have an ESRB rating of T (Teen)
for ESRB Content Descriptor of Violence, suitable for ages 13 or older. To conform
to the wishes of the publisher, Turret Defense will not use blood or any other content
that would lead to further ESRB Content Descriptors related to violence. Wrong:
Turret Defense will appeal to a large audience. Based on the experience of similar
games, it should be a huge financial success in the video games market. We plan to
advertise it heavily with ads on games-related websites with huge traffic. (“A large
2

<!-- Page 14 -->
## Trang 14

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
audience” isn’t a valid fanbase, and it doesn’t explain why they would enjoy it. No
mention of the ERSB rating or whether the game has any age-restricted material.)
Another good example: OrBlitz is expected to receive an ESRB rating of Every-
one. The main target market will be puzzle game fans, but the game’s many original
aspects will attract a wider audience, including people that prefer to buy action-
based games. Real time strategy game fans could also be interested in the game
for its tweakability and other similarities with RTS games. Because of the lack of
graphic violence and the intuitive interfaces, this game can target women as well
as men. The game is relatively cute and colorful, and is expected to appeal to both
American and Japanese audiences due to the content in it.
Notice all the classifications in the example: gender, age, nationality, and genre.
Keep in mind that many more categories may arise depending on your game. Pre-
dictions on the ESRB rating are also welcomed, so some restrictions regarding
violence, sexual content and language should be addressed if needed.
1.4
Định hướng giải pháp
Từviệc xác định rõ nhiệm vụcần giải quyết ởphần 1.2, sinh viên đềxuất định
hướng giải pháp của mình theo trình tựsau: (i) Sinh viên trước tiên trình bày sẽ
giải quyết vấn đềtheo định hướng, phương pháp, thuật toán, kỹthuật, hay công
nghệnào; Đối với đềtài trò chơi thì bổsung thêm thểloại của trò chơi là gì;
Tiếp theo, (ii) sinh viên mô tảngắn gọn giải pháp của mình là gì (khi đi theo định
hướng/phương pháp nêu trên); và sau cùng, (iii) sinh viên trình bày đóng góp chính
của đồán là gì, kết quảđạt được là gì.
Sinh viên lưu ý không giải thích hoặc phân tích chi tiết công nghệ/thuật toán
trong phần này. Sinh viên chỉcần nêu tên định hướng công nghệ/thuật toán, mô tả
ngắn gọn trong một đến hai câu và giải thích nhanh lý do lựa chọn.
1.5
Bốcục đồán
Phần còn lại của báo cáo đồán tốt nghiệp này được tổchức như sau.
Chương 2 trình bày vềv.v.
Trong Chương 3, em/tôi giới thiệu vềv.v.
Chú ý: Sinh viên cần viết mô tảthành đoạn văn đầy đủvềnội dung chương.
Tuyệt đối không viết ý hay gạch đầu dòng. Chương 1 không cần mô tảtrong phần
này.
Ví dụtham khảo mô tảchương trong phần bốcục đồán tốt nghiệp: Chương ***
trình bày đóng góp chính của đồán, đó là một nền tảng ABC cho phép khai phá và
3

<!-- Page 15 -->
## Trang 15

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
tích hợp nhiều nguồn dữliệu, trong đó mỗi nguồn dữliệu lại có định dạng đặc thù
riêng. Nền tảng ABC được phát triển dựa trên khái niệm DEF, là các module ngữ
nghĩa trợgiúp người dùng tìm kiếm, tích hợp và hiển thịtrực quan dữliệu theo mô
hình cộng tác và mô hình phân tán.
Chú ý: Trong phần nội dung chính, mỗi chương của đồán nên có phần Tổng
quan và Kết chương. Hai phần này đều có định dạng văn bản “Normal”, sinh viên
không cần tạo định dạng riêng, ví dụnhư không in đậm/in nghiêng, không đóng
khung, v.v.
Trong phần Tổng quan của chương N, sinh viên nên có sựliên kết với chương
N-1 rồi trình bày sơ qua lý do có mặt của chương N và sựcần thiết của chương này
trong đồán. Sau đó giới thiệu những vấn đềsẽtrình bày trong chương này là gì,
trong các đềmục lớn nào.
Ví dụvềphần Tổng quan: Chương 3 đã thảo luận vềnguồn gốc ra đời, cơ sởlý
thuyết và các nhiệm vụchính của bài toán tích hợp dữliệu. Chương 4 này sẽtrình
bày chi tiết các công cụtích hợp dữliệu theo hướng tiếp cận “mashup”. Với mục
đích và phạm vi của đềtài, sáu nhóm công cụtích hợp dữliệu chính được trình
bày bao gồm: (i) nhóm công cụABC trong phần 4.1, (ii) nhóm công cụDEF trong
phần 4.2, nhóm công cụGHK trong phần 4.3, v.v.
Trong phần Kết chương, sinh viên đưa ra một sốkết luận quan trọng của chương.
Những vấn đềmởra trong Tổng quan cần được tóm tắt lại nội dung và cách giải
quyết/thực hiện như thếnào. Sinh viên lưu ý không viết Kết chương giống hệt Tổng
quan. Sau khi đọc phần Kết chương, người đọc sẽnắm được sơ bộnội dung và giải
pháp cho các vấn đềđã trình bày trong chương. Trong Kết chương, Sinh viên nên
có thêm câu liên kết tới chương tiếp theo.
Ví dụvềphần Kết chương: Chương này đã phân tích chi tiết sáu nhóm công cụ
tích hợp dữliệu. Nhóm công cụABC và DEF thích hợp với những bài toán tích
hợp dữliệu phạm vi nhỏ. Trong khi đó, nhóm công cụGHK lại chứng tỏthếmạnh
của mình với những bài toán cần độchính xác cao, v.v. Từkết quảnghiên cứu và
phân tích vềsáu nhóm công cụtích hợp dữliệu này, tôi đã thực hiện phát triển phần
mềm tựđộng bóc tách và tích hợp dữliệu sửdụng nhóm công cụGHK. Phần này
được trình bày trong chương tiếp theo – Chương 5.
4

<!-- Page 16 -->
## Trang 16

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
Chương này có độdài từ3 đến trang.
Với phương pháp phân tích thiết kếhướng đối tượng, sinh viên sửdụng biểu đồ
use case theo hướng dẫn của template này. Với các phương pháp khác, sinh viên
trao đổi với giáo viên hướng dẫn đểđổi tên và sắp xếp lại đềmục cho phù hợp. Ví
dụ, thay vì sửdụng biểu đồuse case, sinh viên đi theo hướng tiếp cận Agile có thể
dùng User Story.
2.1
Khảo sát hiện trạng
Thông thường, khảo sát chi tiết vềhiện trạng và yêu cầu của phần mềm sẽđược
lấy từba nguồn chính, đó là (i) người dùng/khách hàng, (ii) các hệthống đã có,
(iii) và các ứng dụng tương tự. Sinh viên cần tiến hành phân tích, so sánh, đánh giá
chi tiết ưu nhược điểm của các sản phẩm/nghiên cứu hiện có. Sinh viên có thểlập
bảng so sánh nếu cần thiết. Kết hợp với khảo sát người dùng/khách hàng (nếu có),
sinh viên nêu và mô tảsơ lược các tính năng phần mềm quan trọng cần phát triển.
Đối với đềtài game... This is a key subsection of your document. Here you must
compare your game to others already developed. It is important to give a small
description of the game being compared to, and point out the similarities between
both. This is an excellent opportunity to expand the comparisons that were already
made across the GDD and give the reader a better picture of what the game will
actually be.
At the end, summarise your product’s strong points and convince the reader why
your product would sell despite its competitors. This is the trickiest part, because
you must pick good opponents, otherwise the reader just won’t know what you are
talking about, and still keep your game’s image shining; therefore good writing is
crucial. Your ‘adversaries’ also help with the notion of how big your market can
be.
2.2
Mục đích của trò chơi
Pedagogical objective(s) for educational games, training goal, or intended social
impact. If it is addressing a problem, explain what that problem is (for example,
students have a hard time ...)
2.3
Định hướng sửdụng
How the game is to be inserted into a pedagogical scenario or how will it be used
in training, therapy, rehabilitation, etc. You should distinguish between a game that
is stand alone, a supplement to a class, or working with an instructor
5

<!-- Page 17 -->
## Trang 17

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
2.4
Cơ sởcủa định hướng sửdụng
Is there research that shows that this is apt to be successful? Are there are other
games or applications that take a similar approach? If this is an experiment to see
if it will work, why does the researcher believe that it might?
6

<!-- Page 18 -->
## Trang 18

CHƯƠNG 3. CÔNG NGHỆSỬDỤNG
(optional) Tùy chọn. Sinh viên có thểbỏqua Chương này nếu ứng dung/trò chơi
của sinh viên không sửdụng công nghệ/thuật toán gì nổi bật.
Chương này có độdài không quá 10 trang. Nếu cần trình bày dài hơn, sinh viên
đưa vào phần phụlục. Chú ý đây là kiến thức đã có sẵn; SV sau khi tìm hiểu được
thì phân tích và tóm tắt lại. Sinh viên không trình bày dài dòng, chi tiết. Lưu ý: Sinh
viên tuyệt đối không trình bày các hướng dẫn sửdụng công cụ, hướng dẫn lập
trình với API trong mục này. Nếu muốn, sinh viên có thểđưa các hướng dẫn lập
trình, thiết lập hoặc sửdụng công cụnày vào phần Phụlục.
Với đồán ứng dụng, sinh viên đểtên chương là “Công nghệsửdụng”. Trong
chương này, sinh viên giới thiệu vềcác công nghệ, nền tảng sửdụng trong đồán.
Sinh viên cũng có thểtrình bày thêm nền tảng lý thuyết nào đó nếu cần dùng tới.
Lưu ý đối với đềtài game: Sinh viên không trình bày vềcác công cụlập trình
như Unity, hay các công cụthiết kếnhư 3DS Max, Photoshop trong chương
này.
Với đồán nghiên cứu, sinh viên đổi tên chương thành “Cơ sởlý thuyết”. Khi
đó, nội dung cần trình bày bao gồm: Kiến thức nền tảng, cơ sởlý thuyết, các thuật
toán, phương pháp nghiên cứu, v.v.
Với từng công nghệ/nền tảng/lý thuyết được trình bày, sinh viên phải phân tích
rõ công nghệ/nền tảng/lý thuyết đó dùng đểđểgiải quyết vấn đề/yêu cầu cụthểnào
ởChương 2. Hơn nữa, với từng vấn đề/yêu cầu, sinh viên phải liệt kê danh sách các
công nghệ/hướng tiếp cận tương tựcó thểdùng làm lựa chọn thay thế, rồi giải thích
rõ sựlựa chọn của mình.
Lưu ý: Nội dung ĐATN phải có tính chất liên kết, liền mạch, và nhất quán. Vì
vậy, các công nghệ/thuật toán trình bày trong chương này phải khớp với nội dung
giới thiệu của sinh viên ởphần trước đó.
Trong chương này, đểtăng tính khoa học và độtin cậy, sinh viên nên chỉrõ
nguồn kiến thức mình thu thập được ởtài liệu nào, đồng thời đưa tài liệu đó vào
trong danh sách tài liệu tham khảo rồi tạo các tham chiếu chéo (xem hướng dẫn ở
phụlục A.7)..
7

<!-- Page 19 -->
## Trang 19

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
4.1
Tổng quan trò chơi
Mục này dùng đểviết những thông tin giới thiệu tổng quan nhất vềtrò chơi,
giúp người đọc có thểnhanh chóng hình dung ra trò chơi. Dưới đây là gợi ý một số
thông tin có thểtrình bày trong mục này.
• Tên trò chơi – This is more important than you think even in a non-commercial
environment. It sets the tone for the game’s use and gives it an identity.
• Bản sắc của trò chơi - Game Identity/Mantra: List your single sentence de-
scription of the game that you will use to guide design decisions. (Example:
Stylized action platformer about a meatball fighting the dinner table.)
• Trụcột trò chơi - Game Pillars: List up to 3 words/phrases that convey the
feeling or emotion you want the player to experience. (Example: Fast. Action-
packed. Mayhem.)
• Khẩu hiệu – tag line: is a statement or phrase that brands your game. Famous
tag lines are “Just do it! “Got milk?” “The King of Beers” Or from the video
game world: Dark Souls: “Prepare to Die”, Dead Space: “Only the Dead Sur-
vive”, Deus Ex “Trust no one. Question Everything”, Pokémon: “Gotta catch
em all!”
• Phong cách đồhọa - Once you’ve explained how to play your game, it’s im-
portant to show what your game will look like and what kind of art is behind it,
since that will influence how the elements of your game’s universe will coex-
ist, affecting the emotions of the players. This is a crucial point in the game’s
marketing because it shows the appearance of the game and the feelings it will
pass to the player.
• ...
4.2
Lối chơi
Phần này sẽcho người chơi biết những gì mong đợi. Không nên đi quá sâu vào
chi tiết. Tùy từng trường hợp các bạn có thểthêm các thông tin bổsung, hoặc bỏ
một sốnội dung không áp dụng trong trò chơi của bạn. Nên viết thành đoạn văn,
tránh gạch đầu dòng.
• Ấn tượng ban đầu - (First minutes) This is a subsection of the Gameplay sec-
tion, and it exposes what the player will see in the game when it has just fin-
ished loading. It exposes the actions and reactions between the game and the
8

<!-- Page 20 -->
## Trang 20

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
players during this interval, helping readers understand the game’s progress
throughout the gameplay and giving a better idea of how to play it. It’s also an
important subsection, since it will determine whether or not the game is fun.
• Mục tiêu – What are the objectives of the game? Is it to reach a destination,
retrieve the chalice, accrue the most money, or solve a puzzle in the fastest
amount of time?
• Diễn tiến và luồng trò chơi – (Progression and game flow) How does the
game flow for the game player? Is there an overall scoring and objective for
the game or is it a progression of levels? This is a more detailed subsection of
the Gameplay than the First Minutes. It describes all the options that players
can choose while they’re playing. It’s a kind of flowchart that shows which
reaction each option has, giving a picture of the game as a whole. Generally
it shows a flow of screens (e.g. from the “Main menu” screen it goes to the
“Select level” screen), but you can also put actions and consequences in it
(e.g. if the player chooses the “Mage” character, all the backgrounds will have
a “magical” feeling). It literally explains the way that the game flows, as the
name suggests.
• Nhiệm vụ, thửthách hoặc cấu trúc puzzle
(Hướng dẫn viết và ví dụ) First minute example It’s interesting for you to de-
scribe what the player’s reaction is going to be like as soon as the game loads,
such as describing whether they can start playing right away or if they can navigate
through menus to change some options beforehand, whether the player will have
to learn the controls by trial and error or a tutorial will be presented, whether all
stages will be available at the get-go or if they will have to unlock them in pro-
gression, and so on. Given you have already planned some stages ahead, you could
narrate a short run of the player clearing a stage, describing the enemies and/or
puzzles they had to go through in said stage. Right: After the title screen the player
is presented with a list of games they can join and an option to create a new one.
After selecting the option to create a new game, a list of predefined levels appears
on the right of the screen. (...) After the settings are adjusted, three other players
join, and the game begins. A timer counts down from five while the players get
ready, using the small amount of money they start with to place a few blocks. As
a simple beat plays in the background, the board rotates around the middle of the
screen, revealing the layout of the level. (...) The player’s goals are on each corner
of the board. (...) As soon as the countdown reaches zero, ‘Go!’ is displayed in the
middle of the screen and the orbs start falling from the cloud, creating havoc in
9

<!-- Page 21 -->
## Trang 21

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
their path. (...) The player quickly places a stone corner block on the edge of the
level and the orb bounces off it, only to end up in the player’s goal followed by a
familiar cashier sound. The player’s score and cash are updated to 200, and they
start going through the blocks they can now place (...). Wrong: The game begins
with the players facing each other in opposite corners. Player 1 decides to use all
his money from the get-go and wins the game by using well-placed stone blocks to
earn points.
Gameflow Example A nice complement to the “First minute” would be the
“Game Flow” or a game design flowchart, which is usually represented as a flowchart
or game flow summary. In contrast to the previous subsection, this one won’t focus
on the first impression but rather give an overview of the whole picture, showing
step-by-step which actions the player can take from the moment the game is loaded
to when the player hits the “exit button”, i.e. ends the gaming session—including
the gameplay itself in a somewhat high concept. Remember to be as specific as
possible when creating your game design flowchart.
Right:
Hình 4.1: Good Gameflow Chart
(Example from Drexel Game Design’s Scavenger Hunt GDD.) Creating a very
simple game design flowchart like the one below will not help the creation of the
game.
Wrong:
10

<!-- Page 22 -->
## Trang 22

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.2: Bad Gameflow Chart
(Nothing THIS simple. Include, at least, all the screens that the player will run
through!)
4.3
Cơ chếcủa trò chơi
Đây là mục quan trọng nhất. Nên chia nhỏra thành các subsection và trình
bày chi tiết. Những chủđềnày chỉnói đến nếu có liên quan đến trò chơi của bạn.
Mỗi trò chơi đều khác nhau và không phải nội dung nào cũng đều áp dụng được.
Nên coi đây là checklist đểgiúp bạn nắm bắt mọi thứquan trọng.
4.3.1
Luật
Rules: include both implicit and explicit rules.
4.3.2
Mô hình thếgiới
Think of it as a simulation of a world, how do all the pieces interact? If it is a
puzzle game, there may be no universe to discuss, but there is the layout and the
structure of the puzzle. Included in the universe are
Physics How does the physical universe work? If there are no physics, do not
try to create them.
Economy What is the economy of the game? How does it work? The economy
incudes the items that the player is trying to collect as well as a world economy.
How does a player earn or lose these items?
4.3.3
Các hành động của nhân vật
These include
• Character movement – How does the character move?
• Objects – how to pick them up and move them. Are there key objects of im-
portance that should be identified here? Is there an inventory that the player
maintains or are all interactions transitory?
• Actions – What else can the player (or character) do? Include any in-game
switches and buttons that are used, interacting with objects, and what means
of communication are used
11

<!-- Page 23 -->
## Trang 23

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
• Combat – If there is combat or even conflict, how is this specifically modeled?
What are the differences in weapons?
4.3.4
Luồng màn hình
How each screen is related to every other and a description of the purpose of
each screen
4.3.5
Các tùy chọn trò chơi
What are the options and how do they affect game play? - Replaying and saving
- Cheats and Easter Eggs if there are any
4.3.6
Phản hồi cho người chơi
How can the player tell if they are doing well? Is there mechanisms to tell them
what they are doing wrong?
4.4
Điều khiển
Stating which buttons/keys do what can be troublesome in the case where a
single button performs more than one action (e.g. the ‘A’ button in any 3D Zelda).
Start by including a simple picture of a controller or a keyboard with each button
highlighted with their function in a more general sense. After that, if your game
has advanced combos or something similar to that, explain them carefully, stating
under which conditions each combo is “activated”.
Example:
Hình 4.3: Image from CrunchTime Games Inc’s Shred Nebula document
12

<!-- Page 24 -->
## Trang 24

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
4.5
Cốt truyện
(optional) If you have a puzzle game, there is probably no backstory or story.
As soon as you add an avatar of any sort, you have a story. It may be as simple as
who the character is.
• Backstory. If there is no plot or narrative in the story but you need to under-
stand the background, that is a backstory. The backstory can also be setting
the stage for the story that is going to unfold.
• Plot elements. There are multiple patterns of a plot: the 3-act play, the hero’s
journey, episodic, ... Use one of the models to describe the story of the game.
• Game story progression. Explain how the progression of the plot is exposed
to the player. Remember that there are different approaches to the narrative:
how it is exposed, who is telling it and the sequence that things happen. If you
are using cut scenes to progress the story, describe the cut scenes in detail.
4.6
Thếgiới game
(optional) Describe the general look and feel of world. Of particular importance
is whether the world is broken up into different areas that are relevant to the game.
If it is, describe how they are connected, how the player moves between them, and
how they relate to levels.
4.7
Nhân vật và kẻđịch
Player avatar. Indicate if the user has the ability to define their own avatar and
what options they are able to define. List of characters in the game: identify which
are playable and which are not. If there are characters that are relevant to the game
but never seen, be sure to include them. Include enemies and opponents. If the ene-
mies are classes only, that is fine. Identify the class and if there is a specific number
of them, etc. For each character, give their backstory, personality, appearance and
abilities. Explain the relevance of each player to the story and their relationship to
other characters. If certain of the characters only appear in certain levels or areas,
explain that as well. This is also the place to describe any AI that is used for these
characters.
4.8
Màn chơi
General description of how levels are used. If they are very similar, the detailed
level descriptions need not be very long. For each level, describe what additional
skills or information they are learning? For each level, give a synopsis of the level
and the objectives of that level. If there is introductory material that is required,
how is it provided? There are two key aspects to cover in each level: the game play
13

<!-- Page 25 -->
## Trang 25

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
changes and the content changes. In some cases, both change; in other cases, only
one does. For example, as levels progress, you may give the player less hints so
that they learn the content better and you may increase the frequency of enemies.
For each level, describe how the map changes and whether it is a crafted or proce-
durally generated map. If it is procedurally generated, what are the constraints or
requirements that put on it? Is there a training level or a playable tutorial? How is
the player’s progress assessed at the end of the level? Are they allowed to replay
levels? Does progression through the levels require a specific level of accomplish-
ment (that is are subsequent levels being unlocked)?
Now let’s pretend we have a typical 2D platformer. One of the core elements of
the game is the stages the player has to go through. It’s important that each stage
feels unique so the player won’t feel as if they’re just repeating the same thing over
and over again. On the other hand, the player should still be familiar with the flow
of the stage, e.g. if there’s always a checkpoint somewhere halfway through it, or
some collectible items along the way.
What are the different types of enemies, terrains, doodads, and power-ups, and
do they allow the level designers to come up with many different stages? You could
present some beta stage diagrams to illustrate how will they be carried out.
Example:
14

<!-- Page 26 -->
## Trang 26

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.4: Example level design
4.9
UI
What is the visual system? Specifically, If there is a HUD, what is on it, how
is it displayed and how is it accessed? What menus are included and how are they
navigated? What is the camera model?
Control System – How does the game player control the game? What are the
specific commands? Audio, music, sound effects Game Art – intended style Help
System Settings – what can the user change? Feedback for the Player – How can
the player tell if they are doing well? Is there mechanisms to tell them what they
are doing wrong?
The head-up-display (HUD) is the in-game interface the player will have when
playing the game. Rather than in-game menus like settings or inventory screens,
this refers specifically to the floating windows and bars which don’t normally in-
teract with the game and serve an information-only purpose. This includes health
bars, mini-maps, time counters, equipped items and their amounts, money, etc. Al-
though the size of the HUD will vary according to the game type (MMORPGs and
RTSs will have big HUDs, while side-scrollers and puzzles will have very small
ones), keep in mind that an HUD shouldn’t occupy too much of the screen.
15

<!-- Page 27 -->
## Trang 27

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Example:
Hình 4.5: HUD example
16

<!-- Page 28 -->
## Trang 28

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
5.1
Tổng quan kỹthuật
Technical aspects of the game. These consist of a series of game data, such
as the system requirements on which it will play, the framework in which it was
developed, the method or algorithm it was based on, and the maximum number of
elements that can be rendered on screen. The graphical technical aspects consist of
software used, modeling type, art style and others according to these topics.
The system requirements are the necessary computer settings for the game to
be played, like the size it occupies on the computer’s HD and how much RAM is
needed.
5.2
Thiết kếkiến trúc
5.2.1
Lựa chọn kiến trúc phần mềm
Mục này có độdài từmột đến ba trang. Sinh viên cần lựa chọn kiến trúc phần
mềm cho ứng dụng của mình như: kiến trúc ba lớp MVC, MVP, SOA, Microser-
vice, v.v. rồi giải thích sơ bộvềkiến trúc đó (không giải thích chi tiết/dài dòng). Sử
dụng kiến trúc phần mềm đã chọn ởtrên, sinh viên mô tảkiến trúc cụthểcho ứng
dụng của mình. Gợi ý: sinh viên áp dụng lý thuyết chung vào hệthống/sản phẩm
của mình như thếnào, có thay đổi, bổsung hoặc cải tiến gì không. Ví dụ, thành
phần M trong kiến trúc lý thuyết MVC sẽlà những thành phần cụthểnào (ví dụ: là
interface I + class C1 + class C2, v.v.) trong kiến trúc phần mềm của sinh viên.
5.2.2
Thiết kếtổng quan
Sinh viên vẽbiểu đồgói UML (UML package diagram), nêu rõ sựphụthuộc
giữa các gói (package). SV cần vẽcác gói sao cho chúng được phân theo các tầng
rõ ràng, không được sắp đặt package lộn xộn trong hình vẽ. Sinh viên chú ý các
quy tắc thiết kế(Các gói không phụthuộc lẫn nhau, gói tầng dưới không phụthuộc
gói tầng trên, không phụthuộc bỏqua tầng, v.v.) và cần giải thích sơ lược vềmục
đích/nhiệm vụcủa từng package. SV tham khảo ví dụminh họa trong Hình 5.1
17

<!-- Page 29 -->
## Trang 29

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.1: Ví dụbiểu đồphụthuộc gói
5.2.3
Thiết kếchi tiết gói
Sinh viên thiết kếvà lần lượt vẽbiểu đồthiết kếcho từng package, hoặc một
nhóm các package liên quan đểgiải quyết một vấn đềgì đó. Khi vẽthiết kếgói,
sinh viên chỉcần đưa tên lớp, không cần chỉra các thành viên phương thức và thuộc
tính. SV tham khảo ví dụminh họa trong Hình 5.2.
Sinh viên cần vẽrõ ràng quan hệgiữa các lớp trong biểu đồ. Các quan hệbao
gồm: phụthuộc (dependency), kết hợp (association), kết tập (aggregation), hợp
thành (composition), kếthừa (inheritance), và thực thi (implementation). Các quan
hệnày đều đã được minh họa trong 5.2.
Sau khi vẽhình minh họa, sinh viên cần giải thích ngắn gọn vềthiết kếcủa
mình.
18

<!-- Page 30 -->
## Trang 30

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.2: Ví dụthiết kếgói
5.3
Thiết kếchi tiết
5.3.1
Thiết kếlớp
Phần này có độdài từba đến bốn trang. Sinh viên trình bày thiết kếchi tiết các
thuộc tính và phương thức cho một sốlớp chủđạo/quan trọng nhất của ứng dụng
(từ2-4 lớp). Thiết kếchi tiết cho các lớp khác, nếu muốn trình bày, sinh viên đưa
vào phần phụlục.
Đểminh họa thiết kếlớp, sinh viên thiết kếluồng truyền thông điệp giữa các
đối tượng tham gia cho 2 đến 3 use case quan trọng nào đó bằng biểu đồtrình tự
(hoặc biểu đồgiao tiếp).
5.3.2
Thiết kếcơ sởdữliệu
Phần này có độdài từhai đến bốn trang. Sinh viên thiết kế, vẽvà giải thích biểu
đồthực thểliên kết (E-R diagram). Từđó, sinh viên thiết kếcơ sởdữliệu tùy theo
hệquản trịcơ sởdữliệu mà mình sửdụng (SQL, NoSQL, Firebase, v.v.)
5.4
Xây dựng ứng dụng
5.4.1
Thư viện và công cụsửdụng
Sinh viên liệt kê các công cụ, ngôn ngữlập trình, API, thư viện, IDE, công cụ
kiểm thử, v.v. mà mình sửdụng đểphát triển ứng dụng. Mỗi công cụphải được chỉ
rõ phiên bản sửdụng. SV nên kẻbảng mô tảtương tựnhư Bảng ??. Nếu có nhiều
19

<!-- Page 31 -->
## Trang 31

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
nội dung trình bày, sinh viên cần xoay ngang bảng.
Mục đích
Công cụ
Địa chỉURL
IDE lập trình
Eclipse Oxygen a64 bit
http://www.eclipse.org/
v.v.
v.v.
v.v.
Bảng 5.1: Danh sách thư viện và công cụsửdụng
5.4.2
Kết quảđạt được
Sinh viên trước tiên mô tảkết quảđạt được của mình là gì, ví dụnhư các sản
phẩm được đóng gói là gì, bao gồm những thành phần nào, ý nghĩa, vai trò?
Sinh viên cần thống kê các thông tin vềứng dụng của mình như: sốdòng code,
sốlớp, sốgói, dung lượng toàn bộmã nguồn, dung lượng của từng sản phẩm đóng
gói, v.v. Tương tựnhư phần liệt kê vềcông cụsửdụng, sinh viên cũng nên dùng
bảng đểmô tảphần thông tin thống kê này.
5.5
Sản phẩm
Sinh viên lựa chọn và đưa ra màn hình cho các chức năng chính, quan trọng, và
thú vịnhất. Mỗi giao diện cần phải có lời giải thích ngắn gọn. Khi giải thích, sinh
viên có thểkết hợp với các chú thích ởtrong hình ảnh giao diện.
Đối với đềtài game, sinh viên cần đưa ra các screenshot liên quan đến các chức
năng khác nhau của trò chơi (ví dụcombat, tương tác với NPC, di chuyển, bịtấn
công, sửdụng kỹnăng...) chứkhông phải chỉđưa ra 1 màn hình "in game" duy
nhất. Các màn hình có giao diện quá giống nhau (ví dụcác màn hình inventory,
equipment...) thì có thểbỏqua.
Quan trọng nhất là, sinh viên phải hình dung viết mục này làm sao đểngười
đọc luận văn của các bạn, có thểkhông cần down game của bạn vềhay xem video
quảng cáo vẫn có thểhình dung ra được trò chơi của các bạn như thếnào.
5.6
Kiểm thử
Phần này có độdài từhai đến ba trang. Sinh viên thiết kếcác trường hợp kiểm
thửcho hai đến ba chức năng quan trọng nhất. Sinh viên cần chỉrõ các kỹthuật
kiểm thửđã sửdụng. Chi tiết các trường hợp kiểm thửkhác, nếu muốn trình bày,
sinh viên đưa vào phần phụlục. Sinh viên sau cùng tổng kết vềsốlượng các trường
hợp kiểm thửvà kết quảkiểm thử. Sinh viên cần phân tích lý do nếu kết quảkiểm
thửkhông đạt.
20

<!-- Page 32 -->
## Trang 32

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
5.7
Triển khai
Sinh viên trình bày mô hình và/hoặc cách thức triển khai thửnghiệm/thực tế.
Ứng dụng của sinh viên được triển khai trên server/thiết bịgì, cấu hình như thế
nào. Kết quảtriển khai thửnghiệm nếu có (sốlượng người dùng, sốlượng truy cập,
thời gian phản hồi, phản hồi người dùng, khảnăng chịu tải, các thống kê, v.v.)
• Where is it deployed?
• How can they recreate it?
• What information is needed to get it started? Do not, however, include an
passwords in this document!
• What systems are required to run the game?
• If it is a game that runs on local devices, deployment includes how to rebuild
it and where it needs to be stored for users to be able to download it
• What configurations and settings are required to get the game working?
21

<!-- Page 33 -->
## Trang 33

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
Chương này có độdài tối thiểu 5 trang, tối đa không giới hạn.1 Sinh viên cần
trình bày tất cảnhững nội dung đóng góp mà mình thấy tâm đắc nhất trong suốt
quá trình làm ĐATN. Đó có thểlà một loạt các vấn đềkhó khăn mà sinh viên đã
từng bước giải quyết được, là giải thuật cho một bài toán cụthể, là giải pháp tổng
quát cho một lớp bài toán, hoặc là mô hình/kiến trúc hữu hiệu nào đó được sinh
viên thiết kế.
Chương này là cơ sởquan trọng đểcác thầy cô đánh giá sinh viên. Vì vậy, sinh
viên cần phát huy tính sáng tạo, khảnăng phân tích, phản biện, lập luận, tổng quát
hóa vấn đềvà tập trung viết cho thật tốt. Mỗi giải pháp hoặc đóng góp của sinh viên
cần được trình bày trong một mục độc lập bao gồm ba mục con: (i) dẫn dắt/giới
thiệu vềbài toán/vấn đề, (ii) giải pháp, và (iii) kết quảđạt được (nếu có).
Sinh viên lưu ý không trình bày lặp lại nội dung. Những nội dung đã trình bày
chi tiết trong các chương trước không được trình bày lại trong chương này. Vì vậy,
với nội dung hay, mang tính đóng góp/giải pháp, sinh viên chỉnên tóm lược/mô tả
sơ bộtrong các chương trước, đồng thời tạo tham chiếu chéo tới đềmục tương ứng
trong Chương 5 này. Chi tiết thông tin vềđóng góp/giải pháp được trình bày trong
mục đó.
Ví dụ, trong Chương 4, sinh viên có thiết kếđược kiến trúc đáng lưu ý gì đó, là
sựkết hợp của các kiến trúc MVC, MVP, SOA, v.v. Khi đó, sinh viên sẽchỉmô tả
ngắn gọn kiến trúc đó ởChương 4, rồi thêm các câu có dạng: “Chi tiết vềkiến trúc
này sẽđược trình bày trong phần 5.1".
1Trong trường hợp phần này dưới 5 trang thì sinh viên nên gộp vào phần kết luận, không tách ra
một chương riêng rẽnữa.
22

<!-- Page 34 -->
## Trang 34

CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN
7.1
Kết luận
Sinh viên so sánh kết quảnghiên cứu hoặc sản phẩm của mình với các nghiên
cứu hoặc sản phẩm tương tự.
Sinh viên phân tích trong suốt quá trình thực hiện ĐATN, mình đã làm được
gì, chưa làm được gì, các đóng góp nổi bật là gì, và tổng hợp những bài học kinh
nghiệm rút ra nếu có.
7.2
Hướng phát triển
Trong phần này, sinh viên trình bày định hướng công việc trong tương lai để
hoàn thiện sản phẩm hoặc nghiên cứu của mình.
Trước tiên, sinh viên trình bày các công việc cần thiết đểhoàn thiện các chức
năng/nhiệm vụđã làm. Sau đó sinh viên phân tích các hướng đi mới cho phép cải
thiện và nâng cấp các chức năng/nhiệm vụđã làm.
23

<!-- Page 35 -->
## Trang 35

MỘT SỐLƯU Ý VỀTÀI LIỆU THAM KHẢO
Lưu ý: Sinh viên không được đưa bài giảng/slide, các trang Wikipedia, hoặc các
trang web thông thường làm tài liệu tham khảo.
Một trang web được phép dùng làm tài liệu tham khảo chỉkhi nó là công bố
chính thống của cá nhân hoặc tổchức nào đó. Ví dụ, trang web đặc tảngôn ngữ
XML của tổchức W3C https://www.w3.org/TR/2008/REC-xml-200
81126/ là TLTK hợp lệ.
Có năm loại tài liệu tham khảo mà sinh viên phải tuân thủđúng quy định về
cách thức liệt kê thông tin như sau. Lưu ý: các phần văn bản trong cặp dấu < > dưới
đây chỉlà hướng dẫn khai báo cho từng loại tài liệu tham khảo; sinh viên cần xóa
các phần văn bản này trong ĐATN của mình.
<Bài báo đăng trên tạp chí khoa học: Tên tác giả, tên bài báo, tên tạp chí,
volume, từtrang đến trang (nếu có), nhà xuất bản, năm xuất bản >
[1] E. H. Hovy, “Automated discourse generation using discourse structure rela-
tions," Artificial intelligence, vol. 63, no. 1-2, pp. 341–385, 1993
<Sách: Tên tác giả, tên sách, volume (nếu có), lần tái bản (nếu có), nhà xuất
bản, năm xuất bản>
[2] L. L. Peterson and B. S. Davie, Computer networks: a systems approach.
Elsevier, 2007.
[3] N. T. Hải, Mạng máy tính và các hệthống mở. Nhà xuất bản giáo dục, 1999.
<Tập san Báo cáo Hội nghịKhoa học: Tên tác giả, tên báo cáo, tên hội nghị,
ngày (nếu có), địa điểm hội nghị, năm xuất bản>
[4] M. Poesio and B. Di Eugenio, “Discourse structure and anaphoric accessibil-
ity," in ESSLLI workshop on information structure, discourse structure and dis-
course semantics, Copenhagen, Denmark, 2001, pp. 129–143.
<Đồán tốt nghiệp, Luận văn Thạc sĩ, Tiến sĩ: Tên tác giả, tên đồán/luận văn,
loại đồán/luận văn, tên trường, địa điểm, năm xuất bản>
[5] A. Knott, “A data-driven methodology for motivating a set of coherence
relations," Ph.D. dissertation, The University of Edinburgh, UK, 1996.
<Tài liệu tham khảo từInternet: Tên tác giả(nếu có), tựa đề, cơ quan (nếu
có), địa chỉtrang web, thời gian lần cuối truy cập trang web>
[6] T. Berners-Lee, Hypertext transfer protocol (HTTP). [Online]. Available:
24

<!-- Page 36 -->
## Trang 36

CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN
ftp:/info.cern.ch/pub/www/doc/http-spec.txt.Z (visited on
09/30/2010).
[7] Princeton University, Wordnet. [Online]. Available: http://www.cogs
ci.princeton.edu/~wn/index.shtml (visited on 09/30/2010).
25

<!-- Page 37 -->
## Trang 37

TÀI LIỆU THAM KHẢO
[1] E. H. Hovy, “Automated discourse generation using discourse structure rela-
tions,” Artificial intelligence, vol. 63, no. 1-2, pp. 341–385, 1993.
[2] L. L. Peterson and B. S. Davie, Computer networks: a systems approach. El-
sevier, 2007.
[3] N. T. Hải, Mạng máy tính và các hệthống mở. Nhà xuất bản giáo dục, 1999.
[4] M. Poesio and B. Di Eugenio, “Discourse structure and anaphoric accessibil-
ity,” in ESSLLI workshop on information structure, discourse structure and
discourse semantics, Copenhagen, Denmark, 2001, pp. 129–143.
[5] A. Knott, “A data-driven methodology for motivating a set of coherence rela-
tions,” Ph.D. dissertation, The University of Edinburgh, UK, 1996.
[6] T. Berners-Lee, Hypertext transfer protocol (HTTP). [Online]. Available: ftp:
/info.cern.ch/pub/www/doc/http-spec.txt.Z (visited on
09/30/2010).
[7] Princeton University, Wordnet. [Online]. Available: http://www.cogsci.
princeton.edu/~wn/index.shtml (visited on 09/30/2010).
26

<!-- Page 38 -->
## Trang 38

PHỤLỤC
27

<!-- Page 39 -->
## Trang 39

A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP
Quy định chung
Dưới đây là một sốquy định và hướng dẫn viết đồán tốt nghiệp mà bắt buộc
sinh viên phải đọc kỹvà tuân thủnghiêm ngặt.
Sinh viên cần đảm bảo tính thống nhất toàn báo cáo (font chữ, căn dòng hai bên,
hình ảnh, bảng, margin trang, đánh sốtrang, v.v.). Đểlàm được như vậy, sinh viên
chỉcần sửdụng các định dạng theo đúng template ĐATN này. Khi paste nội dung
văn bản từtài liệu khác của mình, sinh viên cần chọn kiểu Copy là “Text Only” để
định dạng văn bản của template không bịphá vỡ/vi phạm.
Tuyệt đối cấm sinh viên đạo văn. Sinh viên cần ghi rõ nguồn cho tất cảnhững
gì không tựmình viết/vẽlên, bao gồm các câu trích dẫn, các hình ảnh, bảng biểu,
v.v. Khi bịphát hiện, sinh viên sẽkhông được phép bảo vệĐATN.
Tất cảcác hình vẽ, bảng biểu, công thức, và tài liệu tham khảo trong ĐATN nhất
thiết phải được SV giải thích và tham chiếu tới ít nhất một lần. Không chấp nhận
các trường hợp sinh viên đưa ra hình ảnh, bảng biểu tùy hứng và không có lời mô
tả/giải thích nào.
Sinh viên tuyệt đối không trình bày ĐATN theo kiểu viết ý hoặc gạch đầu dòng.
ĐATN không phải là một slide thuyết trình; khi người đọc không hiểu sẽkhông có
ai giải thích hộ. Sinh viên cần viết thành các đoạn văn và phân tích, diễn giải đầy
đủ, rõ ràng. Câu văn cần đúng ngữpháp, đầy đủchủngữ, vịngữvà các thành phần
câu. Khi thực sựcần liệt kê, sinh viên nên liệt kê theo phong cách khoa học với
các ký tựLa Mã. Ví dụ, nhiều sinh viên luôn cảm thấy hối hận vì (i) chưa cốgắng
hết mình, (ii) chưa sắp xếp thời gian học/chơi một cách hợp lý, (iii) chưa tìm được
người yêu đểchia sẻquãng đời sinh viên vất vả, và (iv) viết ĐATN một cách cẩu
thả.
Trong một sốtrường hợp nhất thiết phải dùng các bullet đểliệt kê, sinh viên cần
thống nhất Style cho toàn bộcác bullet các cấp mà mình sửdụng đến trong báo
cáo. Nếu dùng bullet cấp 1 là hình tròn đen, toàn bộbáo cáo cần thống nhất cách
dùng như vậy; ví dụnhư sau:
• Đây là mục 1 – Thực sựkhông còn cách nào khác tôi mới dùng đến việc bullet
trong báo cáo.
• Đây là mục 2 – Nghĩ lại thì tôi có thểkhông cần dùng bullet cũng được. Nên
tôi sẽxóa bullet và tổchức lại hai mục này trong báo cáo của mình cho khoa
học hơn. Tôi muốn thầy cô và người đọc cảm nhận được tâm huyết của tôi
28

<!-- Page 40 -->
## Trang 40

PHỤLỤC A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP
trong từng trang báo cáo ĐATN.
A.1
Ngành học
Sinh viên lưu ý viết đúng ngành/chuyên ngành trên bìa và trên gáy theo đúng
quy định của Trường. Ngành học hay chuyên ngành học phụthuộc vào ngành học
mà sinh viên đăng ký. Sinh viên có thểđăng nhập trên trang quản lý học tập của
mình đểxem lại chính xác ngành học của mình.
Một sốví dụsinh viên có thểtham khảo dưới đây, trong trường hợp có chuyên
ngành thì sinh viên không cần ghi chuyên ngành:
Đối với kỹsư chính quy: TừK61 trởvềtrước: Ngành Kỹthuật phần mềm Từ
K62 trởvềsau: Ngành Khoa học máy tính Đối với cửnhân: Ngành Công nghệ
thông tin Đối với chương trình EliteTech: Chương trình Việt Nhật/KSTN: Ngành
Công nghệthông tin Chương trình ICT Global: Ngành Information Technology
Chương trình DS&AI: Ngành Khoa học dữliệu
A.2
Đánh dấu (bullet) và đánh số(numering)
Việc sửdụng danh sách trong LaTeX khá đơn giản và không yêu cầu sinh viên
phải thêm bất kỳgói bổsung nào. LaTeX cung cấp hai môi trường liệt kê đó là:
• Đánh dấu (bullet) là kiểu liệt kê không có thứtự. Đểsửdụng kiểu liệt kê đánh
dấu, chúng ta khai báo như sau
\begin{itemize}
\item Nội dung thứnhất được viết ởđây.
\item Nội dung thứhai được viết ởđây.
\item ...
\end{itemize}
• Đánh số(numering) là kiểu liệt kê có thứtự. Đểsửdụng kiểu liệt kê đánh số,
chúng ta khai báo như sau
\begin{enumerate}
\item Nội dung thứnhất được viết ởđây.
\item Nội dung thứhai được viết ởđây.
\item ...
\end{enumerate}
Chú ý các nội dung trình bày trong cảhai môi trường liệt kê theo sau lệnh \item.
Ngoài ra LaTeX còn cung cấp một sốkiểu liệt kê khác, sinh viên có thểtham khảo
tại https://www.overleaf.com/learn/latex/Lists
29

<!-- Page 41 -->
## Trang 41

PHỤLỤC A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP
Col1
Col2
Col2
Col3
1
6
87837
787
2
7
78
5415
3
545
778
7507
4
545
18744
7560
5
88
788
6344
Bảng A.1: Table to test captions and labels.
Hình A.1: Internet vạn vật
A.3
Cách thêm bảng
Bảng A.1 là ví dụvềcách tạo bảng. Tất cảcác bảng biểu phải được đềcập
đến trong phần nội dung và phải được phân tích và bình luận. Chú ý: Tạo bảng
trong Latex khá phức tạp và mất thời gian, vì vậy sinh viên có thểsửdụng các
công cụhỗtrợtạo bảng (Ví dụ: https://www.tablesgenerator.com/).
Sinh viên có thểtìm hiểu sâu hơn vềcách chèn ảnh trong Latex tại link https:
//www.overleaf.com/learn/latex/Tables.
A.4
Chèn hình ảnh
Hình A.1 là ví dụvềcách chèn ảnh. Lưu ý chú thích của hình vẽđược đặt ngay
dưới hình vẽ. Sinh viên có thểtìm hiểu sâu hơn vềcách chèn ảnh trong Latex tại
https://www.overleaf.com/learn/latex/Inserting_Images.
Chú ý, tất cảcác hình vẽphải được đềcập đến trong phần nội dung và phải được
phân tích và bình luận.
A.5
Tài liệu tham khảo
Cách liệt kê
Áp dụng cách liệt kê theo quy định của IEEE. Ví dụcủa việc trích dẫn như sau
30

<!-- Page 42 -->
## Trang 42

PHỤLỤC A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP
scott2013sdn. Cụthể, sinh viên sửdụng lệnh \cite{} như sau ashton2009internet.
Chỉnhững tài liệu được trích dẫn thì mới xuất hiện trong phần Tài liệu tham khảo.
Tài liệu tham khảo cần có nguồn gốc rõ ràng và phải từnguồn đáng tin cậy. Hạn
chếtrích dẫn tài liệu tham khảo từcác website, từwikipedia.
Các loại tài liệu tham khảo
Các nguồn tài liệu tham khảo chính là sách, bài báo trong các tạp chí, bài báo
trong các hội nghịkhoa học và các tài liệu tham khảo khác trên internet.
A.6
Cách viết phương trình và công thức toán học
Các gói amsmath, amssymb, amsfonts hỗtrợviết phương trình/công thức toán
học đã được bổsung sẵn ởphần đầu của file main.tex. Một ví dụvềtạo phương
trình (A.1) như sau
F(x) =
Z a
b
1
3x3
(A.1)
Phương trình A.1 là ví dụvềphương trình tích phân. Một phương trình khác không
được đánh sốthứtự(gán nhãn)
x[tn] =
1
√
N
N−1
X
k=0
X[fk]ej2πnk/N
Phương trình này thểhiện phép biến đổi Fourier rời rạc ngược (IDFT).
A.7
Qui cách đóng quyển
Phần bìa trước chếbản theo qui định; bìa trước và bìa sau là giấy liền khổ. Sử
dụng keo nhiệt đểdán gáy khi đóng quyển thay vì sửdụng băng dính và dập ghim
như mô tảởHình A.3 Phần gáy ĐATN cần ghi các thông tin tóm tắt sau: Kỳlàm
ĐATN - Ngành đào tạo - Họvà tên sinh viên - Mã sốsinh viên. Ví dụ:
2022.1 - KỸTHUẬT MÁY TÍNH - NGUYỄN VĂN A - 20221234
Qui cách ghi chữphần gáy như hình dưới đây:
31

<!-- Page 43 -->
## Trang 43

PHỤLỤC A. HƯỚNG DẪN VIẾT ĐỒÁN TỐT NGHIỆP
Hình A.2: Qui cách đóng quyển đồán
Hình A.3: Qui cách đóng quyển đồán
32

<!-- Page 44 -->
## Trang 44

B. ĐẶC TẢUSE CASE
Nếu trong nội dung chính không đủkhông gian cho các nội dung cần viết (ví dụ
cấu hình, mã nguồn v.v...) thì liệt kê ởđây.
B.1
Đặc tảuse case “Thống kê tình hình mượn sách”
. . .
B.2
Máy trạng thái của nhân vật "Thỏ"
. . .
33