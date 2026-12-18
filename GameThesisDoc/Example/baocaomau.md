# baocaomau.pdf

- Số trang: 70

## Mục lục (Bookmarks)
- GIỚI THIỆU ĐỀ TÀI (tr. 11)
  - Đặt vấn đề (tr. 11)
  - Mục tiêu đề tài (tr. 11)
  - Phạm vi và đối tượng người chơi (tr. 12)
  - Định hướng giải pháp (tr. 12)
  - Bố cục đồ án (tr. 13)
- KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU (tr. 14)
  - Khảo sát hiện trạng (tr. 14)
  - Mục đích của trò chơi (tr. 18)
  - Định hướng sử dụng (tr. 18)
  - Cơ sở của định hướng sử dụng (tr. 18)
- CÔNG NGHỆ SỬ DỤNG (tr. 20)
  - Cinemachine (tr. 20)
  - AI Navigation (tr. 20)
  - Post Processing (tr. 21)
- THIẾT KẾ TRÒ CHƠI (tr. 22)
  - Tổng quan trò chơi (tr. 22)
  - Lối chơi (tr. 22)
  - Cơ chế của trò chơi (tr. 23)
    - Luật (tr. 23)
    - Mô hình thế giới (tr. 24)
    - Các hành động của nhân vật (tr. 25)
    - Phản hồi cho người chơi (tr. 25)
  - Điều khiển (tr. 25)
  - Cốt truyện (tr. 26)
  - Nhân vật và kẻ địch (tr. 26)
  - Màn chơi (tr. 29)
  - UI (tr. 32)
- THỰC NGHIỆM VÀ ĐÁNH GIÁ (tr. 36)
  - Tổng quan kỹ thuật (tr. 36)
  - Thiết kế kiến trúc (tr. 36)
    - Lựa chọn kiến trúc phần mềm (tr. 36)
    - Thiết kế tổng quan (tr. 37)
    - Thiết kế chi tiết gói (tr. 38)
  - Thiết kế chi tiết (tr. 45)
  - Xây dựng ứng dụng (tr. 48)
    - Thư viện và công cụ sử dụng (tr. 48)
    - Kết quả đạt được (tr. 49)
  - Sản phẩm (tr. 49)
  - Kiểm thử (tr. 58)
  - Triển khai (tr. 61)
- CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT (tr. 62)
  - Hệ thống hành vi nâng cao (tr. 62)
    - AI Director (tr. 62)
    - Hệ thống Controller quái vật (tr. 64)
  - Hệ thống Game Event (tr. 65)
- KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN (tr. 67)
  - Kết luận (tr. 67)
  - Hướng phát triển (tr. 67)
- TÀI LIỆU THAM KHẢO (tr. 70)

---

<!-- Page 1 -->
## Trang 1

ĐẠI HỌC BÁCH KHOA HÀ NỘI
ĐỒÁN TỐT NGHIỆP
Trò chơi sinh tồn kinh dịThe Unseen với hệthống
hành vi nâng cao
LÊ MINH NGHĨA
nghia.lm207694@sis.hust.edu.vn
Chương trình đào tạo: Kỹthuật phần mềm
Giảng viên hướng dẫn:
TS. Trịnh Thành Trung
Chữkí GVHD
Khoa:
Khoa học máy tính
Trường:
Công nghệthông tin và Truyền thông
HÀ NỘI, 06/2025

<!-- Page 2 -->
## Trang 2

LỜI CẢM ƠN
Em xin gửi lời cảm ơn sâu sắc tới thầy Trịnh Thành Trung, người đã ủng hộvà tận
tâm hướng dẫn trong suốt quá trình thực hiện đồán của em.
Em cũng xin gửi lời cảm ơn đến tất cảthầy cô trong Trường Đại học Khoa học
và Công nghệHà Nội nói chung và các thầy cô tại trường CNTT và TT nói riêng.
Những người đã truyền đạt kiến thức cảcơ bản và chuyên ngành, cung cấp một nền
tảng lý thuyết vững chắc. Đó là sựhỗtrợvô giá trong suốt hành trình học tập và
thực hiện đồán của em.
Ngoài ra, em vô cùng biết ơn gia đình, những người đã tạo điều kiện cho em cơ
hội được thửthách bản thân theo đuổi học tập dưới ngôi trường Bách khoa và ủng
hộhết mình. Sựgiúp đỡkhông ngừng nghỉđó là nguồn động lực vô giá trong công
việc học tập và đặc biệt là hoàn thành đồán tốt nghiệp này của em.
Với hạn chếvềthời gian và kinh nghiệm của một sinh viên, đồán này sẽcòn có
một sốthiếu sót. Tuy nhiên, với những kiến thức và động lực đã truyền dạy và tích
lũy, em sẽtiếp tục học hỏi và phát triển trên con đường sựnghiệp trong tương lai.
Em xin chân thành cảm ơn !

<!-- Page 3 -->
## Trang 3

TÓM TẮT NỘI DUNG ĐỒÁN
Trò chơi điện tửđang là một chuyên ngành lớn được rất nhiều người quan tâm
và phát triển vô cùng mạnh mẽ, đặc biệt trong những năm trởlại đây. Trong đó,
nổi bật phải kểđến thểloại sinh tồn kinh dị. Đây là dòng game tập trung vào trải
nghiệm cảm giác sống còn và tâm lý căng thẳng như chính nhân vật mình nhập
vai. Một sốcái tên lớn nổi tiếng của thểloại có thểkểđến như Outlast, Amnesia,
F.E.A.R,...
Theo thời gian phát triển, kinh dịsinh tồn cũng phải đối mặt nhiều vấn đềvà
phải chuyển mình thay đổi. Nhiều tựa game sinh tồn kinh dịchọn cách pha trộn
thêm các thểloại hành động hoặc cơ chếphức tạp đểđem lại sựmới mẻcho người
chơi. Có một sốkhác tìm kiếm sựthay đổi trong cải thiện các yếu tốlỗi thời như
cốt truyện, môi trường nhằm duy trì và phát triển thếmạnh vốn có của dòng game.
Trước những luồng phát triển mới hiện nay, kinh dịsinh tồn được đánh giá có thị
trường lớn và có độphổbiến cao, dễđược người chơi đón nhận. Bản thân thểloại
này cũng đã hình thành một cộng đồng người chơi lớn mạnh trung thành với các
yếu tốđặc trưng của dòng game. Vì thế, hướng phát triển của đồán này là một tựa
game sinh tồn kinh dịtập trung vào yếu tốtruyền thống nhắm tới bộphận người
chơi khổng lồnày. Các cơ chếtrong trò chơi được thiết kếđểbổtrợcho lối chơi
ẩn nấp, chạy trốn kết hợp cốt truyện ẩn giấu và tiết lộmột cách chậm rãi nhằm tạo
sựbí ẩn và tính trinh thám. Đồhọa 3D được thiết kếchân thực giúp người chơi dễ
dàng nhập tâm vào các tình huống nhân vật phải đối mặt. Trò chơi hứa hẹn sẽlà
một trải nghiệm tương tác khó quên và ấn tượng cảvới người chơi mới và các tín
đồtrung thành của thểloại này.

<!-- Page 4 -->
## Trang 4

MỤC LỤC
CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI.........................................................
1
1.1 Đặt vấn đề............................................................................................
1
1.2 Mục tiêu đềtài .....................................................................................
1
1.3 Phạm vi và đối tượng người chơi ............................................................
2
1.4 Định hướng giải pháp............................................................................
2
1.5 Bốcục đồán ........................................................................................
3
CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU.............................
4
2.1 Khảo sát hiện trạng...............................................................................
4
2.2 Mục đích của trò chơi............................................................................
8
2.3 Định hướng sửdụng..............................................................................
8
2.4 Cơ sởcủa định hướng sửdụng ...............................................................
8
CHƯƠNG 3. CÔNG NGHỆSỬDỤNG.................................................... 10
3.1 Cinemachine ........................................................................................ 10
3.2 AI Navigation....................................................................................... 10
3.3 Post Processing..................................................................................... 11
CHƯƠNG 4. THIẾT KẾTRÒ CHƠI ...................................................... 12
4.1 Tổng quan trò chơi................................................................................ 12
4.2 Lối chơi ............................................................................................... 12
4.3 Cơ chếcủa trò chơi ............................................................................... 13
4.3.1 Luật.......................................................................................... 13
4.3.2 Mô hình thếgiới ........................................................................ 14
4.3.3 Các hành động của nhân vật........................................................ 15
4.3.4 Phản hồi cho người chơi.............................................................. 15
4.4 Điều khiển ........................................................................................... 15

<!-- Page 5 -->
## Trang 5

4.5 Cốt truyện............................................................................................ 16
4.6 Nhân vật và kẻđịch............................................................................... 16
4.7 Màn chơi ............................................................................................. 19
4.8 UI ....................................................................................................... 22
CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ ....................................... 26
5.1 Tổng quan kỹthuật ............................................................................... 26
5.2 Thiết kếkiến trúc.................................................................................. 26
5.2.1 Lựa chọn kiến trúc phần mềm ..................................................... 26
5.2.2 Thiết kếtổng quan...................................................................... 27
5.2.3 Thiết kếchi tiết gói .................................................................... 28
5.3 Thiết kếchi tiết..................................................................................... 35
5.4 Xây dựng ứng dụng............................................................................... 38
5.4.1 Thư viện và công cụsửdụng....................................................... 38
5.4.2 Kết quảđạt được ........................................................................ 39
5.5 Sản phẩm............................................................................................. 39
5.6 Kiểm thử.............................................................................................. 48
5.7 Triển khai ............................................................................................ 51
CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT...................... 52
6.1 Hệthống hành vi nâng cao .................................................................... 52
6.1.1 AI Director................................................................................ 52
6.1.2 Hệthống Controller quái vật ....................................................... 54
6.2 Hệthống Game Event ........................................................................... 55
CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN ............................. 57
7.1 Kết luận............................................................................................... 57
7.2 Hướng phát triển................................................................................... 57
TÀI LIỆU THAM KHẢO......................................................................... 60

<!-- Page 6 -->
## Trang 6

DANH MỤC HÌNH VẼ
Hình 2.1
Screenshot môi trường màn chơi trong Outlast [2] . . . . . .
4
Hình 2.2
Trò chơi Amnesia : The Dark Descent [3]
. . . . . . . . . .
5
Hình 2.3
Hệthống Behavior Tree của Alien [6]
. . . . . . . . . . . .
6
Hình 2.4
Ảnh chụp gameplay của trò chơi Alien Isolation [5] . . . . .
7
Hình 4.1
Luồng trò chơi trong The Unseen . . . . . . . . . . . . . . .
13
Hình 4.2
Các phím được sửdụng trong The Unseen . . . . . . . . . .
16
Hình 4.3
Model nhân vật Alan Murin ởgóc nhìn thứba. . . . . . . . .
17
Hình 4.4
Model của Demon trong game . . . . . . . . . . . . . . . .
17
Hình 4.5
Model của Stalker trong game. . . . . . . . . . . . . . . . .
18
Hình 4.6
Sơ đồtầng một màn chơi thứnhất
. . . . . . . . . . . . . .
20
Hình 4.7
Sơ đồtầng hai màn chơi thứnhất . . . . . . . . . . . . . . .
20
Hình 4.8
Sơ đồtầng hầm màn chơi nhất . . . . . . . . . . . . . . . .
21
Hình 4.9
Sơ đồmàn chơi thứhai . . . . . . . . . . . . . . . . . . . .
22
Hình 4.10 UI của Main Menu
. . . . . . . . . . . . . . . . . . . . . .
23
Hình 4.11 Màn hình Loading . . . . . . . . . . . . . . . . . . . . . . .
23
Hình 4.12 Mô hình HUD . . . . . . . . . . . . . . . . . . . . . . . . .
24
Hình 4.13 Biểu diễn năng lượng của đèn pin
. . . . . . . . . . . . . .
24
Hình 5.1
Biểu đồphụthuộc gói . . . . . . . . . . . . . . . . . . . . .
27
Hình 5.2
Gói Scriptable Object . . . . . . . . . . . . . . . . . . . . .
29
Hình 5.3
Gói Objective . . . . . . . . . . . . . . . . . . . . . . . . .
30
Hình 5.4
Gói Sound . . . . . . . . . . . . . . . . . . . . . . . . . . .
30
Hình 5.5
Gói Interact Object . . . . . . . . . . . . . . . . . . . . . .
31
Hình 5.6
Gói Level . . . . . . . . . . . . . . . . . . . . . . . . . . .
32
Hình 5.7
Gói UI . . . . . . . . . . . . . . . . . . . . . . . . . . . . .
33
Hình 5.8
Gói Player . . . . . . . . . . . . . . . . . . . . . . . . . . .
33
Hình 5.9
Gói Monster . . . . . . . . . . . . . . . . . . . . . . . . . .
34
Hình 5.10 Gói Manager
. . . . . . . . . . . . . . . . . . . . . . . . .
35
Hình 5.11 Lớp MonsterController . . . . . . . . . . . . . . . . . . . .
35
Hình 5.12 Lớp IState . . . . . . . . . . . . . . . . . . . . . . . . . . .
36
Hình 5.13 Lớp StalkerController . . . . . . . . . . . . . . . . . . . . .
37
Hình 5.14 Lớp DemonController . . . . . . . . . . . . . . . . . . . . .
38
Hình 5.15 Màn hình chính gameplay . . . . . . . . . . . . . . . . . . .
40
Hình 5.16 Nhận nhiệm vụmới . . . . . . . . . . . . . . . . . . . . . .
40
Hình 5.17 Ném đồvật
. . . . . . . . . . . . . . . . . . . . . . . . . .
41
iii

<!-- Page 7 -->
## Trang 7

Hình 5.18 Tương tác với chìa khóa . . . . . . . . . . . . . . . . . . . .
41
Hình 5.19 Cập nhật nhiệm vụvà lời thoại nhân vật . . . . . . . . . . .
42
Hình 5.20 Đọc tài liệu . . . . . . . . . . . . . . . . . . . . . . . . . .
42
Hình 5.21 Trốn trong tủđồ. . . . . . . . . . . . . . . . . . . . . . . .
43
Hình 5.22 Nhập sốvào bảng mã điện tử. . . . . . . . . . . . . . . . .
43
Hình 5.23 Màn hình lưu tiến trình . . . . . . . . . . . . . . . . . . . .
44
Hình 5.24 Màn hình tạm dừng game . . . . . . . . . . . . . . . . . . .
44
Hình 5.25 Màn hình load save file . . . . . . . . . . . . . . . . . . . .
45
Hình 5.26 Quái vật trong màn chơi . . . . . . . . . . . . . . . . . . . .
45
Hình 5.27 Quái vật ngửi mùi người chơi . . . . . . . . . . . . . . . . .
46
Hình 5.28 Quái vật tàng hình . . . . . . . . . . . . . . . . . . . . . . .
46
Hình 5.29 Quái vật tấn công người chơi . . . . . . . . . . . . . . . . .
47
Hình 5.30 Màn hình Game Over . . . . . . . . . . . . . . . . . . . . .
47
Hình 6.1
Thông sốđiều chỉnh của AI Director . . . . . . . . . . . . .
52
Hình 6.2
Công thức tính toán giá trịFear theo phiên . . . . . . . . . .
53
Hình 6.3
Ví dụvềảnh hưởng của biến nhớsmell level tới hành vi quái
vật Stalker . . . . . . . . . . . . . . . . . . . . . . . . . . . . . .
54
Hình 6.4
Áp dụng GameEventMutiple . . . . . . . . . . . . . . . . .
56
iv

<!-- Page 8 -->
## Trang 8

DANH MỤC BẢNG BIỂU
Bảng 5.1
Danh sách thư viện và công cụsửdụng
. . . . . . . . . . .
39
Bảng 5.2
Thống kê thông tin sản phẩm . . . . . . . . . . . . . . . . .
39
Bảng 5.3
Kiểm thửchức năng tương tác với cửa . . . . . . . . . . . .
48
Bảng 5.4
Kiểm thửchức năng lưu dữliệu
. . . . . . . . . . . . . . .
49
Bảng 5.5
Kiểm thửcác hành vi của quái vật . . . . . . . . . . . . . .
50
v

<!-- Page 9 -->
## Trang 9

DANH MỤC TỪVIẾT TẮT
Viết tắt
Tên tiếng Anh
Tên tiếng Việt
AI
Artificial Intelligence
Trí tuệnhân tạo
HUB
Heads-Up Display
Màn hình hiển thịHead-up
UI
User Interface
Giao diện người dùng
FPS
First person shooter
Trò chơi bắn súng góc nhìn thứnhất
CNTT
Information Technology
Công nghệthông tin
TT
Communication Technology
Truyền thông

<!-- Page 10 -->
## Trang 10

DANH MỤC THUẬT NGỮ
Thuật ngữ
Ý nghĩa
Game
Trò chơi
Player
Người chơi
Gameplay
Lối chơi
Item
Vật phẩm nhặt được
Asset
Tài nguyên của sản phẩm
Screenshot
Ảnh chụp màn hình
Cutscene
Các đoạn hoạt ảnh chèn vào trong trò chơi

<!-- Page 11 -->
## Trang 11

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
1.1
Đặt vấn đề
Các tựa game thểloại kinh dịsinh tồn là sựpha trộn giữa hành động nhập vai và
kinh dị, thường tập trung vào cảm giác sống còn cho người chơi. Các điểm chung
thường thấy ởviệc hạn chếkhảnăng di chuyển của nhận vật trong trò chơi thông
qua các yếu tốmôi trường như sương mù, thời tiết hay kẻđịch. Các vật phẩm và tài
nguyên sửdụng cần thiết đều bịgiới hạn hoặc loại bỏyêu cầu người chơi phải liên
tục tìm kiếm xuyên suốt tiến trình chơi. Các sựkiện hù dọa cũng được thêm vào
trong suốt tiến trình game nhằm tăng cảm giác sợhãi.
Thuật ngữkinh dịsinh tồn xuất hiện lần đầu từsau sựthành công của tựa game
Resident Evil (1996). Hiện nay, trong bối cảnh công nghệđi lên và thịhiếu của
người chơi ngày càng cao, yêu cầu người chơi ngày càng tăng lên. Thêm vào đó,
các pha hù dọa, thứđặt nền móng cho thểloại kinh dịđã không còn hiệu quảtrước
sựbão hòa của dòng game, dễbịngười chơi nắm bắt sau lần chơi đầu tiên. Thế
mạnh của một dòng game đã trởthành rào cản.
Sựthay đổi trởthành một tất yếu. Các trò chơi thuộc thểloại này đã liên tục đưa
ra các hướng phát triển sáng tạo mới trong nội dung, lối chơi và trải nghiệm. Một
ví dụlà F.E.A.R ra mắt 2005 chuyển giao sang hệthống góc nhìn thứnhất và tạo
ra cơ chếchiến đấu và di chuyển linh hoạt như một tựa game FPS. Dead Space ra
mắt 2008 đem bối cảnh trò chơi vào khoa học giảtưởng. Và gần đây có Resident
Evil 8 đem trởlại yếu tốcủa FPS và hành động.
1.2
Mục tiêu đềtài
Trong Đồán tốt nghiệp này, em quyết định thực hiện phát triển trò chơi tên The
Unseen. Tựa game này thiết kếđểgiữlại các yếu tốcơ bản của thểloại như lối chơi
hạn chế, ánh sáng và âm thanh. Lối chơi không thúc đẩy chiến đấu trực tiếp, và
người chơi phải học cách né tránh kẻthù hoặc biến môi trường thành bất lợi cho
chúng. Mục tiêu sẽbao gồm:
• Các màn hù dọa đơn thuần thay thếsang một hệthống sựkiện ngẫu nhiên.
Các yếu tốnhư môi trường, lối chơi hay hoàn toàn ngẫu nhiên được đưa vào
khi xem xét kích hoạt các sựkiện.
• Môi trường được thiết kếkhép kín và tăm tối, sát theo yêu cầu thểloại. Cốt
truyện sẽđược bật mí qua thông tin rời rạc. Người chơi không cần toàn bộ
thông tin đểhoàn thành trò chơi nhưng thu hút tìm hiểu thêm vềthếgiới
game, cho phép tính giá trịchơi lại
1

<!-- Page 12 -->
## Trang 12

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
• Xây dựng mô hình hành vi phức tạp cho quái vật, khiến chúng trởnên nguy
hiểm và khó đoán hơn, chú trọng vào tính không chắc chắn vốn có của thểloại
này.
1.3
Phạm vi và đối tượng người chơi
Dựa vào các yếu tốmáu me, bạo lực và nặng tâm lý cần có của kinh dịsinh
tồn và đánh giá của các game cùng thểloại, The Unseen dựđoán sẽnhận đánh giá
M (Mature 17+) dựa theo hệthống đánh giá ESRB. Do đó, trò chơi sẽhướng tới
nhóm người chơi độtuổi từ17 trởlên, đặc biệt những người trung thành với thể
loại kinh dịsinh tồn thuần túy. Những người yêu thích các thểloại trinh thám và
giải đốcũng có thểquan tâm đến nhờcác cơ chếẩn nấp và giải đốcũng như yếu tố
bí ẩn. Trò chơi sẽhướng đến tập trung trên nền tảng hỗtrợPC, có thểchơi ngoại
tuyến nhưng có khảnăng mởrộng đểđưa lên các nền tảng khác sau này.
1.4
Định hướng giải pháp
Dựa vào các phạm vi và mục tiêu đã được nêu ra, em đềxuất xây dựng cho một
tựa game sinh tồn kinh dịvới nhiều màn chơi. Trò chơi tập trung vào xây dựng môi
trường thiếu ánh sáng và cốt truyện tuy tuyến tính nhưng được ẩn giấu và tạo ra sự
tò mò. Người chơi thực hiện một chuỗi các nhiệm vụđược giao trong khi bịtruy
đuổi bởi một con quái vật xuyên suốt màn chơi. Đểthực hiện được điều đó, em đã
quyết định sửdụng Unity game engine - một công cụphát triển mạnh mẽvà linh
hoạt. Đồhọa đểởđịnh dạng 3D nhằm tạo cảm giác chân thực và căng thẳng cho
người chơi. Ngoài các chức năng cơ bản như di chuyển giới hạn, nhặt vật phẩm, tìm
kiếm thông tin, người chơi còn phải tương tác nhiều với môi trường và tìm ra các
cơ chếẩn trong mỗi màn chơi phục vụcho việc trốn tránh con quái vật, thứcũng
sẽhọc hỏi hành vi mới từlối chơi của họ.
Đóng góp chính của đồán này là hệthống AI nhiều tầng. Quái vật sẽsửdụng
hai hệthống AI liên kết với nhau. Hệthống thứnhất là một State Machine được
gắn với quái vật chỉđịnh các hành vi và hành động của nó. Còn hệthống thứhai sẽ
là một AI đạo diễn kiểm soát các yếu tốmôi trường của màn chơi như vịtrí nhân
vật, tiến trình game và lối chơi của người dùng. Hai hệthống này liên lạc với nhau
giúp quái vật thay đổi hành vi và khiến nó khó đoán trước đồng thời cũng điều tiết
nhịp độmàn chơi. Hệthống này cũng có thểmởrộng và tăng lên theo quy mô của
dựán, giúp sửdụng dễdàng trong quá trình phát triển trong tương lai cho dựán
này cũng như các dựán tiềm năng khác.
Ngoài ra, một hệthống sựkiện ngẫu nhiên sẽđược phát triển đểbổtrợcho hệ
thống AI trên. Sản phẩm được kỳvọng là một tựa game kinh dịsinh tồn thuần túy
có giá trịchơi lại cao, giúp đem lại trải nghiệm chân thực cho người chơi.
2

<!-- Page 13 -->
## Trang 13

CHƯƠNG 1. GIỚI THIỆU ĐỀTÀI
1.5
Bốcục đồán
Phần còn lại của báo cáo đồán tốt nghiệp này được tổchức như sau.
Chương 2, em sẽtrình bày vềtình hình khảo sát thực tếvà phân tích các trò chơi
kinh dịsinh tồn nổi bật hiện có. Nó xác định các xu hướng thiết kếchính, các tính
năng cần có và những hạn chếchung sẽgặp phải trong quá trình thực hiện đồán
này. Phân tích này cung cấp nền tảng đểhiểu nhu cầu thịtrường và đặt ra các mục
tiêu cho lộtrình phát triển của "The Unseen".
Trong Chương 3, em sẽgiới thiệu vềcác kỹthuật thiết kếvà nền tảng lý thuyết
được sửdụng trong quá trình phát triển. Nội dung bao gồm lựa chọn công cụtrò
chơi và các package quan trọng được sửdụng.
Chương 4 sẽcung cấp thông tin toàn diện và tổng quan thiết kếcủa trò chơi
"The Unseen". Chương này đềcập tới các khái niệm được sửdụng, thiết kếnhân
vật, thiết kếmàn chơi và giao diện người dùng. Mỗi phần phân tích cụthểvào các
khía cạnh của thiết kế, nêu chi tiết cách chúng đóng góp vào trải nghiệm chung của
người chơi.
Trong Chương 5, em sẽtrình bày vềviệc triển khai thực tế. Nội dung bao gồm
thiết kếkiến trúc tổng, thiết kếgói chi tiết và các áp dụng của các công cụvà thư
viện nêu ởChương 3. Chương này cũng trình bày kết quảcủa quá trình phát triển,
bao gồm hình ảnh thông tin và màn hình trong trò chơi cũng như đưa ra các bảng
đánh giá hiệu suất và chức năng của trò chơi thông qua thửnghiệm.
Chương 6 sẽnêu lên các giải pháp và đóng góp chính của dựán, đặc biệt tập
trung vào hệthống AI đã được phát triển. Chương này cũng đềcập đến các đóng
góp quan trọng khác, chẳng hạn như hệthống game event dùng đểliên lạc giữa các
hệthống chính.
Chương 7 là kết luận cuối cùng, đưa ra tóm tắt những kết quảđạt được của dự
án, so sánh sản phẩm cuối cùng với các trò chơi hiện có tương tựvà từđó chỉra
những gì đã thành công và những gì vẫn cần được cải thiện. Phần này cũng đặt ra
các nhiệm vụtrong tương lai, bao gồm việc xây dựng bổsung các màn chơi còn
lại, cải thiện thêm các yếu tốmôi trường và xây dựng thêm kẻđịch mới trong trò
chơi.
3

<!-- Page 14 -->
## Trang 14

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
2.1
Khảo sát hiện trạng
Thểloại kinh dịsinh tồn trên thực tếkhông có một khung định nghĩa chính xác
vì nó là tổng hợp của nhiều yếu tốvà cơ chếkhác nhau với mục đích là hạn chế
hành động người chơi và tạo cảm giác tâm lý ngột ngạt. Dù thuật ngữnày được sử
dụng lần đầu nhắc tới Resident Evil ra mắt 1996, những nguồn cảm hứng của dòng
game này có thểđã xuất hiện từcác tựa game như Sweet Home ra mắt 1989 và
Alone in the Dark bản gốc năm 1992, đặt ra nền móng các yếu tốgốc của thểloại
kinh dịsinh tồn. Có tuổi đời hơn 30 năm, Survival Horror đã trải qua nhiều giai
đoạn thay đổi dẫn đến vô sốcác dòng game theo nhiều hướng phát triển khác nhau.
Các nhà phát triển không ngừng sáng tạo đưa vào những yếu tốđặc biệt, biến này
thành một sân chơi đa dạng với yếu tốhành động, tâm lý và thậm chí phiêu lưu cho
mỗi tựa game [1].
Ví dụđầu tiên là Outlast, một trong những dòng game nổi tiếng nhất khi nhắc
tới thểloại kinh dịsinh tồn [2].
Hình 2.1: Screenshot môi trường màn chơi trong Outlast [2]
Dựa trên các câu chuyện từcác thí nghiệm MKUltra thực sựdo CIA tiến hành
vào những năm 50, 60 và 70 tại Hoa Kỳvà Canada, người chơi nhập vai vào một
phóng viên tựdo điều tra cơ sởtrên núi Massive. Khi đến nơi, họnhận ra nơi đây
đã rơi vào hỗn loạn và giờmắc kẹt trong một hành lang với đầy rẫy những kẻtâm
thần sẽtruy đuổi và tấn công người chơi. Mặc dù có một cốt truyện chi tiết và hấp
dẫn, Outlast không bao giờđưa ra một đoạn hội thoại rõ ràng, không có đoạn cắt
4

<!-- Page 15 -->
## Trang 15

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
cảnh nào. Thay vào đó, toàn bộcâu chuyện bí ẩn của trò chơi được kểthông qua
cuộc điều tra của nhân vật chính khi anh ta chạy trốn qua các hành lang quanh co
của tòa nhà đồsộ, khám phá ra tài liệu, tìm manh mối và đôi khi nói chuyện với
nhân vật. Vềmặt thiết kế, thếmạnh của game là sửdụng các yếu tốmáu me từmôi
trường khép kíp ngột ngạt và hình ảnh biểu diễn tra tấn thểxác, liên tục duy trì sự
căng thẳng và nhập tâm vào màn chơi. Hình 2.1 là một ví dụvềthiết kếmôi trường
trong game. Outlast cũng nặng trong sửdụng nhiều pha hù dọa truyền thống cùng
các tín hiệu âm thanh chân thực được việc sắp xếp cẩn thận. Chúng vừa làm tăng
yếu tốđáng sợ, vừa đểthông báo người chơi nhận biết vịtrí kẻđịch.
Một tựa game nổi bật khác là Amnesia The Dark Descent, ra mắt năm 2010.
The Dark Descent là kẻtiên phong trong việc xây dựng lại các giá trịvà cơ chế
của kinh dịsinh tồn cổđiển [3]. Câu chuyện trong Amnesia được đầy vềbối cảnh
thếkỷ19 tại lâu đài Brennenburg tối tăm và đáng sợ. Người chơi được đặt vào góc
nhìn thứnhất của nhân vật Daniel, người vừa tỉnh dậy trong những hành lang tối
tăm và trống trải của lâu đài Brennenburg ởPhổ. Anh ta giờđây phải chạy trốn các
mối nguy hiểm đang truy đuổi và giải quyết các câu đốđểkhám phá chân tướng
câu chuyện phía sau những ký ức bịmất.
Hình 2.2: Trò chơi Amnesia : The Dark Descent [3]
Tựa game đi theo lối chơi thuần của kinh dịsinh tồn, đặt người chơi vào một
không gian ngột ngạt với di chuyển hạn chế, tước đi hầu hết cơ chếchiến đấu hành
động. Đây là tiêu chuẩn không chỉkhai dựng lên cảdòng game Amnesia mà còn là
nguồn cảm hứng cho rất nhiều cơ chếcủa dòng game khác, trong đó có cảOutlast,
được nhắc tới trong một buổi phỏng vấn với các nhà phát triển [4]. Tuy vậy, điều
5

<!-- Page 16 -->
## Trang 16

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
làm Amnesia khác biệt chính là cơ chếSanity (độtỉnh táo). Sựtỉnh táo bịgiảm
khi ởtrong bóng tối quá lâu, chứng kiến, những sựkiện bất ổn hoặc nhìn trực tiếp
vào quái vật. Nếu thanh đo này bịthấp sẽgây ra ảo giác thịgiác và thính giác và
tăng khảnăng thu hút quái vật, thậm chí kết thúc game ởnhững cấp độkhó hơn.
Nó khiến cho cảbóng tối là kẻđịch mà người chơi phải né tránh và tìm các nguồn
sáng, thứgiúp khôi phục sựtỉnh táo. Daniel có thểsửdụng hộp quẹt đểđốt nến
hoặc đèn lồng đốt dầu. Tuy nhiên, sốlượng hộp quẹt và lượng dầu có sẵn đều bị
hạn chế, thậm chí còn hạn chếhơn ởnhững cấp độkhó hơn. Bên cạnh đó, các bản
nhạc trong Amnesia hoàn toàn đặt ởcác nốt thấp rùng rợn kéo dài, bổtrợthêm vào
cơ chếSanity và khiến người chơi chìm vào thếgiới tăm tối của game. Hình 2.2 là
một screenshot ví dụtrong The Dark Descent.
Sau dòng game Amnesia, ta có sựra đời của Alien Isolation, được lấy cảm hứng
và thiết kếsao cho mang lại cảm giác giống với bộphim Alien gốc 1979 [5]. Môi
trường và vật dụng thiết kếtheo góc nhìn tương lai phong cách lofi những năm
1970 kết hợp với âm thanh vô cùng chân thực được người chơi nhập tâm hết mức
vào không gian viễn tưởng của game. Người chơi cũng được cho nhiều các cơ chế
hơn đểlựa chọn như chếtạo dụng cụ, trao đổi vật phẩm và thậm chí sửdụng vũ
khí. Tuy phần cốt truyện và nhân vật không được đánh giá cao, thứlàm nên tên tuổi
của Alien Isolation là hệthống AI kẻđịch. Con quái vật chính trong game, Alien
có hai AI hỗtrợcho nó khi săn đuổi người chơi.
Hình 2.3: Hệthống Behavior Tree của Alien [6]
Thứnhất là micro hay alien AI điều khiển các hành vi của quái vật thông qua
một hệthống cây hành vi Behavior Tree. Tommy Thompson trong bài báo của
mình đăng trên GameDeveloper đã chỉra cây hành vi này có tổng cộng hơn 36
6

<!-- Page 17 -->
## Trang 17

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
nhánh hành vi khác nhau với nhiều node hành vi bịkhóa lại chỉmởkhi có chỉthị
trong một sốtrường hợp nhất định [6] . Hình 2.3 cho thấy một phần của cây hành vi
Alien trong game. Hệthống thứhai đảm nhiệm đưa ra chỉthịlà marco hay director
AI. Nó theo dõi mọi yếu tốmôi trường như vịtrí nhân vật, vật phẩm họđang cầm,
tốc độdi chuyển, đểtừđó hướng dẫn quái vật truy đuổi người chơi. Alien trởthành
một con quái vật sống, phản ứng như một con thú săn mồi có trí tuệvà thay đổi
chiến thuật với từng người chơi khác nhau, là thứkiểm soát cuộc chơi. Chính yếu
tốnày đưa tựa game lên một tầm cao mới, được coi là một trong những trò chơi
sinh tồn kinh dịhay nhất từng được ra mắt. Hình 2.4 là một screenshot lấy từtrong
trò chơi Alien Isolation.
Hình 2.4: Ảnh chụp gameplay của trò chơi Alien Isolation [5]
Có thểthấy các tựa game kinh dịsinh tồn trên đều tập trung vào cải thiện yếu
tốkinh dị. Những hạn chếvềlối chơi và cách sửdụng các màn hù dọa đểduy trì
căng thẳng cho người chơi. Hình ảnh và âm thanh được kết hợp hài hòa mang lại
cho người chơi cảm giác nhập tâm chân thực vào chính nhân vật trong game. Yếu
điểm vốn có là cốt truyện tuyến tính được cải thiện bằng lối chơi khám phá đánh
vào sựbí ẩn. Thêm vào đó, việc sửdụng các màn hù dọa được áp dụng một cách
cẩn thận, tránh gây cảm giác giảtạo và nhanh chóng mất hiệu quả.
Dựa vào phân tích trên, đồán sẽhướng tới ba yêu cầu đểkiểm soát các hạn chế
của các tựa game hiện nay. Thứnhất, cốt truyện nên được đểẩn giấu và các thông
tin bịgiới hạn đểbuộc người chơi phải suy đoán và tìm kiếm. Tiếp theo đó, các sự
kiện hù dọa sẽcó thêm yếu tốẩn đểngười chơi không đoán trước được việc kích
hoạt nó. Điều này khiến cho mỗi lần chơi sẽcó sựthay đổi nhỏ, tạo cảm giác hứng
7

<!-- Page 18 -->
## Trang 18

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
thú. Và cuối cùng, một hệthống AI cho kẻđịch sẽđược thêm vào đểgiúp duy trì sự
căng thẳng và khó đoán khi người chơi buộc phải ứng biến. Hệthống AI sẽgiảm
độphức tạp đi so với tựa game Alien: Isolation, phù hợp với thiết kếcác màn chơi
nhỏhơn nhưng vẫn có khảnăng mởrộng cho các màn chơi mới. Hơn nữa AI cũng
kiểm soát nhịp độtrò chơi đểđảm bảo người chơi không bịquá căng thẳng hay đưa
cho quái vật quá nhiều lợi thếkhông đáng có.
2.2
Mục đích của trò chơi
Mục đích của "The Unseen" là tạo ra trải nghiệm chơi game độc đáo, cho phép
người chơi tận hưởng cảm giác hồi hộp và chân thực của không gian bí ẩn. Bằng
cách thiết kếtối giản các cơ chếtương tác người chơi, tựa game đảm bảo rằng
người chơi mới có thểnhanh chóng làm quen và đắm mình vào trải nghiệm mà
không cảm thấy choáng ngợp. Trò chơi cũng khuyến khích họtùy chỉnh các tiếp
cận các vấn đềvà thửthách từsốlượng lựa chọn giới hạn, kích thích sựsáng tạo
và suy luận. Cách tiếp cận này không chỉphục vụcác khán giảcủa thểloại kinh dị
sinh tồn mà còn hướng tới những người chơi hiếu kỳmuốn thửcảm giác được thử
thách trong cuộc đấu trí với quái vật.
2.3
Định hướng sửdụng
"The Unseen" sẽphát triển là một game độc lập trên nền tảng PC và có thểmở
rộng trên console trong tương lai. Đến với các game kinh dịsinh tồn, thứngười
chơi tìm kiếm đương nhiên không là thoát lo lắng hay thư giãn đơn thuần. Người
chơi sẽtận hưởng cảm giác hồi hộp từsựtruy đuổi của quái vật, đắm chìm vào ánh
sáng và âm thanh của môi trường trong game. Sựtò mò và hiếu kỳthúc đầy họtìm
kiếm các mẩu thông tin dù ít ỏi nhất, suy đoán vềcâu truyện bí ẩn đằng sau các gợi
ý đểlại. Đương nhiên game cũng sẽđưa ra những lợi thếnhất định cho người chơi
đểhọkhông cảm thấy chán nản khi bịbắt mà chỉnh cách tiếp cận và vượt qua thử
thách.
2.4
Cơ sởcủa định hướng sửdụng
Việc tìm kiếm sựgiải trí của trong một tựa game kinh dịnghe có phần ngược
đời. Tuy nhiên, theo nghiên cứu của Recreational Fear Lab công bố[7] , các tác giả
đã thực hiện trên những người từ12 tới 57 tuổi, tham gia tiếp xúc với trải nghiệm
ngôi nhà ma ám đểnghiên cứu ảnh hưởng của nỗi sợhãi. Phân tích cho thấy khi
người tham gia trải qua một màn hù dọa, cơ thểhọsẽrơi vào trạng thái tựvệtự
nhiên. Tuy nhiên vì họkhông nằm trong hoàn cảnh nguy hiểm thật sự, các phản
ứng này đơn giản đem lại cảm giác phấn khích tương tựnhư thểthao cảm giác
mạnh. .
Kết quảcủa nghiên cứu này còn chỉra mối quan hệhình chữU ngược giữa nỗi
8

<!-- Page 19 -->
## Trang 19

CHƯƠNG 2. KHẢO SÁT VÀ PHÂN TÍCH YÊU CẦU
sợhãi và sựhứng thú dựa trên các đo lường vềnhịp tim, máy ghi âm và miêu tảtrải
nghiệm. Có một mức độsợhãi tối ưu - một điểm hoàn hảo khi nỗi sợđem lại cảm
giác phấn khích tối đa đối với những người tham gia.
Ởmột nghiên cứu khác cũng thuộc Recreational Fear Lab [8] , họthực hiện
khảo sát lên những người hâm mộthểloại kinh dịvà cách họphục hồi trong và sau
đại dịch COVID-19. Gần với dựđoán, kết quảcho thấy những người hâm mộphim
kinh dịthểhiện khảnăng phục hồi tốt hơn trong đại dịch và những người hâm mộ
thểloại "chuẩn bịgiảtưởng" (phim và game vềchủđềtận thếvà sinh tồn) thểhiện
cảkhảnăng phục hồi tâm lý và sựchuẩn bịtốt hơn nữa. Nó ủng hộý tưởng rằng
các thểloại truyền thông kinh dịcó thểlà một mô phỏng hữu ích cho cảcác kịch
bản cụthểvà đem lại kinh nghiệm liên quan đến việc điều chỉnh cảm xúc, kiềm
chếcăng thẳng trong các tình huống phức tạp.
Các nghiên cứu này đều hỗtrợcho cơ sởcủa định hướng sửdụng game kinh dị
như một công cụgiải trí thông qua đan xen giữa cảm giác hồi hộp và thư giãn, giúp
giảm căng thẳng và tạo ra khoảng thời gian vui vẻcho người chơi. Như đã đềra,
"The Unseen" cung cấp hệthống kiểm soát đảm bảo nhịp độcủa trò chơi phù hợp
với cá nhân, duy trì sựhứng thú của người chơi.
9

<!-- Page 20 -->
## Trang 20

CHƯƠNG 3. CÔNG NGHỆSỬDỤNG
3.1
Cinemachine
Cinemachine là một bổtrợmạnh mẽcủa Unity được sửdụng đểquản lý camera
trong trò chơi. Nó cho phép điều khiển camera một cách linh hoạt và dễdàng
hơn. Việc này được thực hiện thông qua sửdụng hai thành phần chính. Đầu tiên
là Cinemachine Brain, thành phần điều khiển và quản lý các Cinemachine Virtual
Camera hiện có trong scene. Brain hoạt động như một bộđiều phối, lựa chọn giữa
các Virtual Camera và áp dụng thiết lập của chúng vào camera chính. Thành phần
thứhai là Cinemachine Virtual Camera, các camera ảo với các thiết lập được tùy
chỉnh sẵn đểđiều khiển góc. Thông qua biến Priority và Cinemachine Brain, các
camera phục vụcho việc tạo ra các góc quay điện ảnh khi thay đổi camera.
Ngoài ra, Cinamachine còn cung cấp một sốchức năng khác như :
• Camera Smoothing : Là tính năng điều chỉnh độmượt của chuyển động mà khi
camera theo dõi nhân vật. Smoothing giúp làm giảm sựthay đổi đột ngột trong
chuyển động camera, tạo cảm giác tựnhiên khi nhân vật di chuyển nhanh hoặc
khi có những thay đổi đột ngột vềgóc nhìn.
• Camera Shake : Tạo ra hiệu ứng rung lắc đểtạo hiệu ứng khi có các tác động
lực mạnh trong game, chẳng hạn như khi vật thểva chạm mạnh hoặc quái vật
tấn công.
Việc sửdụng Cinemachine hỗtrợđểquản lý các góc quay camera, giúp tạo ra
các trải nghiệm mượt mà và nhập tâm cho người chơi, đặc biệt khi cần chuyển cảnh
trong cutscene, ẩn nấp hay khi bịquái vật bắt.
3.2
AI Navigation
Đây là một package do chính Unity phát triển và phát hành dưới dạng essential
package [9]. AI Navigation này cho phép người sửdụng tạo ra các nhân vật có thể
di chuyển thông minh xung quanh thếgiới trò chơi [10]. Các nhân vật này sửdụng
lưới chỉdẫn được tạo tựđộng từđịa hình và thiết lập người dùng lựa chọn. Trong
"The Unseen", hệthống dẫn đường này kết hợp với AI director của em đểcho phép
quản lý tối đa màn chơi. Nhờthế, quái có thểtiếp nhận được các thông tin như
khoảng cách tới người chơi, những vịtrí nào có thểdi chuyển được và các điểm
quan trọng. Điều này giúp tạo ra các hành vi thông minh và phản ứng lại với hành
động của người chơi, tạo trải nghiệm chơi trò chơi thửthách và hứng thú cho người
chơi.
10

<!-- Page 21 -->
## Trang 21

CHƯƠNG 3. CÔNG NGHỆSỬDỤNG
3.3
Post Processing
Hậu xửlý (Post processing) là thuật ngữchung cho hiệu ứng xửlý hình ảnh toàn
màn hình xảy ra sau khi camera nhận thông tin nhưng trước khi được hiển thịtrên
màn hình. Post Processing cũng là tên của Unity package sửdụng đểthực hiện việc
đó, cung cấp một sốhiệu ứng hậu xửlý và hiệu ứng toàn màn hình có thểcải thiện
đáng kểgiao diện ứng dụng theo ý muốn với thời gian thiết lập ngắn. Một sốhiệu
ứng nổi bật như
• Ambient Occlusion : giúp tính toán các điểm trong cảnh tiếp xúc với ánh sáng
xung quanh. Từđó, nó làm tối các khu vực bịẩn khỏi ánh sáng xung quanh.
• Bloom : làm cho các vùng sáng trong trong cảnh sáng hơn bằng cách tạo ra
các viền sáng kéo dài từtâm vùng sáng. Điều này mô phỏng hiệu ứng mà máy
ảnh thực tếtạo ra khi ánh sáng tràn ngập ống kính.
• Screen Space Reflection: là hiệu ứng tạo ra những hình chiếu mô phỏng bề
mặt sàn ướt hoặc vũng nước. Hiệu ứng này cũng áp dụng cho cảGameObject
tĩnh và động đểtạo ra những phản chiếu chân thực.
Post processing được sửdụng đểhình ảnh chân thật hơn cho trò chơi. Điểm hữu
ích của package này là nó tương thích với các thành phần khác được sửdụng như
Cinemachine, Light và Reflection Probe, giúp việc điều chỉnh trởnên dễdàng.
11

<!-- Page 22 -->
## Trang 22

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
4.1
Tổng quan trò chơi
• Tên trò chơi : The Unseen
• Bản sắc của trò chơi : Sựhồi hộp, căng thẳng khi truy đuổi bởi các con quái
vật với cốt truyện đầy bí ẩn.
• Trụcột trò chơi :Horror (kinh dị), Stealth (lén lút) và Mystery (bí ẩn).
• Khẩu hiệu : "Có những thứnên mãi mãi ởtrong bóng tối".
• Phong cách đồhọa : được thiết kế3D theo phong cách chân thực. Các thiết
kếđược lấy cảm hứng những năm 70 và 80 ởMỹ, kết hợp một sốyếu tốgiả
tưởng nhẹ.
4.2
Lối chơi
Vềấn tượng ban đầu, người chơi sẽđược nhập vai vào nhân vật chính của game,
một nhà báo tựdo trên đường tìm kiếm các bí ẩn bên trong cơ sởnghiên cứu, cách
biệt với thếgiới bên ngoài. Sau màn hình tiêu đề, họsẽlập tức bịcuốn vào sựtăm
tối trên nền âm thanh trầm thấp đến tĩnh mịch làm tăng thêm căng thẳng. Từgiây
phút đó, người chơi sẽbước vào cuộc khám phá những bí ẩn kinh hoàng, giữvững
tinh thần trước những thửthách và trải nghiệm sựđáng sợvô hình đang chiếm lấy
không gian khép kíp này.
Mục tiêu: Vào vai của nhà báo tựdo Alan Murin, người chơi sẽphải khám phá
bí ẩn bịẩn giấu ởcơ sởtâm thần bỏhoang này qua từng màn chơi. Nhiệm vụđó
sẽkhông dễdàng khi các mẩu thông tin quan trọng bịgiấu đi rải rác giữa các khu
vực và những con quái vật rùng rợn đang truy đuổi họ. Người chơi sẽphải sửdụng
khảnăng suy đoán từđó giải các mật mã, tìm các item cần thiết, hoàn thành theo
chỉdẫn đểtừđó tiến sâu hơn vào bên trong cơ sởnghiên cứu.
Diễn tiến và luồng trò chơi: Sau khi khởi động trò chơi, người dùng sẽtừmàn
hình MainMenu, lựa chọn giữa NewGame, LoadGame đểvào chơi hoặc ExitGame
đểthoát game. LoadGame sẽđưa họmột danh sách các savefile hiện có và thông
báo nếu chưa có savefile nào được khởi tạo. Trong khi NewGame sẽbắt đầu một
lượt chơi mới từmàn hướng dẫn của trò chơi. MainMenu cũng bao gồm Option-
Menu, nơi cho phép người chơi thay đổi các tùy chọn giữa cài đặt âm thanh, điều
khiển và hình ảnh. Trong quá trình chơi, người dùng có thểmởPauseMenu lên bất
cứlúc nào đểquay lại MainMenu hoặc mởOptionMenu đểtùy chỉnh cho trò chơi.
Hình 4.1 cho thấy luồng bắt đầu từmenu chính đến menu tùy chọn phân nhánh ra
12

<!-- Page 23 -->
## Trang 23

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
các điều chỉnh chi tiết và cung cấp các đường dẫn đểbắt đầu game mới hoặc chơi
tiếp save file hiện có.
Hình 4.1: Luồng trò chơi trong The Unseen
Nhiệm vụ, thửthách hoặc cấu trúc puzzle: Trò chơi sẽcó một chuỗi chỉdẫn
tuyến tính người chơi làm theo với mục đích là hoàn thành nhiệm vụđiều tra và
lấy được thông tin cần thiết. Các chỉdẫn này sẽkích hoạt lần lượt và có thểhoàn
thành trước. Người chơi thu thập manh mối được đểlại mà còn phải thu thập các
vật phẩm phục vụcho quá trình này. Các câu đốđược thiết kếkhông quá khó, chỉ
bao gồm tìm các chìa khóa đểmởkhóa khu vực và tìm mã sốchính xác cho các
bảng điện tử. Thông tin của các câu đốnày chỉyêu cầu sựsuy đoán cẩn thận và thu
thập đủtài liệu là có thểgiải mã được.
Thửthách lớn nhất là sựtruy đuổi của con quái vật trong màn chơi. Các con
quái vật khác nhau có đặc tính và thói quen riêng, yêu cầu người chơi thửnghiệm,
suy đoán hoặc tìm được thông tin của chúng. Các hành vi của quái cũng sẽthay
đổi tùy vào gameplay của người chơi nhờmột hệthống AI giám sát và các biến ghi
nhớthông tin.
4.3
Cơ chếcủa trò chơi
4.3.1
Luật
Sau màn chơi hướng dẫn, người chơi được 1 chiếc đèn pin đểsoi sáng, thứsẽ
tiêu hao năng lượng mỗi khi đang bật. Tiêu hoa càng nhiều năng lượng thì độsáng
13

<!-- Page 24 -->
## Trang 24

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
càng giảm và sẽtắt khi năng lượng về0. Khi đó người chơi phải tìm pin đểthay thế
vào. Nhiệm vụcủa người chơi là đi tìm thông tin cần thiết thông qua các vật phẩm
tương tác, sau đó tìm đến đích đến chỉđịnh đểsang màn chơi tiếp theo. Đểphục vụ
thực hiện hai mục tiêu này, cách chỉdẫn sẽđược đưa lên màn hình thoát chốc cho
biết người chơi phải đi đâu và tìm item nào. Những mảnh giấy và tài liệu được để
lại nhằm cung cấp thông tin cần thiết vềcốt truyện và thực hiện nhiệm vụ. Những
chiếc chìa khóa nhặt được dùng đểmởkhóa các căn phòng và khu vực mới và chai
lon nhỏđểném dụquái vật. Riêng vật phẩm ném chỉcó thểnhặt một vật mỗi lần
và sẽcó một biểu tượng góc dưới bên phải hiển thịhọcó đang cầm thứgì trên tay
không.
Đối mặt với nhân vật chính là những con quái vật đi tuần quanh màn chơi. Các
màn chơi chỉcó một con quái duy nhất và mỗi loại quái sẽcó các tương tác môi
trường và hành vi khác nhau như bịthu hút đi bởi tiếng động lạdo người chơi tạo
ra. Tuy nhiên hãy cẩn thận, vì quái vật cũng có thểhọc hỏi từcác hành động đó và
thay đổi đểđối phó lại nhân vật. Người chơi không có cách nào đểtấn công và sẽ
bịhạgục ngay lập tức khi bịchúng bắt được. Lúc đó, màn hình kết thúc sẽhiện ra,
đưa ra lựa chọn bấm replay đểquay lại điểm save gần nhất. Vì thếcách duy nhất
đểchống trảlà người chơi phải ẩn nấp, né tránh tầm nhìn của quái vật và trốn thoát
nhanh chóng. Trong map có các tủđồvà gầm giường cho phép người chơi trốn vào
đểtránh sựtruy đuổi của quái vật.
Người chơi có thểlưu tiến trình game ởcác bốt điện thoại cốđịnh trong màn
chơi. Quá trình lưu sẽtốn một khoảng thời gian và họsẽkhông thểlưu tiến trình
nếu quái ởquá gần. Một sốcánh cửa có khóa đặc biệt và yêu cầu nhân vật phải
nhập mã sốđúng. Việc nhập sai có thểdẫn tới báo động, gây thu hút sựchú ý lớn
từquái vật. Màn chơi cũng có các sựsựkiện được kích hoạt khi người chơi đến
gần. Chúng sẽkhông gây nguy hiểm trực tiếp cho người chơi nhưng một sốsẽcó
thểkèm theo tiếng động lớn hoặc ảnh hưởng đến lối đi của màn chơi. Điều kiện
xảy ra sựkiện cũng được ngẫu nhiên nên người chơi không thểđoán trước được ở
các lần chơi kếtiếp.
4.3.2
Mô hình thếgiới
Thếgiới của tựa game được tóm gọn trong các khu vực của cơ sởnghiên cứu
lấy bối cảnh ởMỹnhững năm 70 - 80 của thếkỷtrước. Mọi hoạt động và bối cảnh
lịch ởđây cũng giống thếgiới thực và được mô phỏng lại qua phong cách đồhọa.
Ngoài ra, phần lớn thời gian người chơi sẽbịbiệt lập với thếgiới bên ngoài trong
không gian khép kíp của tòa nhà.
14

<!-- Page 25 -->
## Trang 25

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
4.3.3
Các hành động của nhân vật
Người chơi có thểdi chuyển trong màn chơi dùng các tổhợp phím chỉđịnh. Việc
di chuyển tạo ra tiếng bước chân có thểthu hút sựchú ý của quái vật. Nhân vật có
thểgiảm tiếng ồn bằng cách cúi người xuống. Ngược lại họcũng có thểchuyển
sang chạy nhưng làm thếsẽgây ra nhiều tiếng động hơn và tiếng lớn hơn. Nhân
vật cũng chỉcó thểchạy trong 1 thời gian ngắn hạn chếbởi thanh thểlực. Thanh
này sẽhồi sau một thời gian cốđịnh và chỉhồi khi nhân vật không chạy. Trò chơi
không cung cấp cơ chếchiến đấu và tập trung vào ẩn nấp và trốn tránh. Bù lại họ
có thểtương tác với nhiều vật dụng bao gồm nhặt item, mởkhóa cửa và trốn vào tủ.
Người chơi có thểnhặt vô hạn pin nhưng chỉcó thểcầm một vật phẩm ném trong
bất cứthời gian nào.
4.3.4
Phản hồi cho người chơi
Trong quá trình chơi, các chỉdẫn nhiệm vụsẽhiện lên cho biết người chơi phải
làm những gì. Nếu người chơi tìm được các thông tin tài liệu quan trọng, âm thanh
tín hiệu vang lên và nhân vật chính Murin sẽcó những lời thoại phân tích vềcác
dữliệu vừa có được, ám chỉngười chơi đang đi đúng hướng
Người chơi cũng cần lắng nghe các tiếng động xung quanh. Quái vật sẽphát ra
các tiếng động chỉđịnh một hành động nào đó của nó như ngửi mùi, tiếng bước
chân, gầm cảnh báo kẻđịch. Một sốhành động cũng sẽbịnhân vật coi là nguy
hiểm sẽbịcảnh báo như người chơi cốlưu tiến trình khi quái vật ởquá gần hay
trốn ởtrong tủđồquá nhiều lần sẽkhiến phát ra tiếng tim đập.
4.4
Điều khiển
The Unseen có điều khiển đơn giản đểngười chơi dễtiếp cận và làm quan.
Nhân vật chính di chuyển sửdụng 4 phím WASD truyền thống. Giữnút Shift khi
di chuyển sẽkhiến nhân vật chuyển sang chạy, tăng tốc độdi chuyển và gây ra
nhiều tiếng động hơn. Ngược lại, nhấn Ctrl sẽkhiến nhân vật cúi người xuống và di
chuyển chậm lại. Chuột được sửdụng đểđiều khiển camera quan sát xung quanh
cũng như lựa chọn trong các giao diện menu của game.
Nhân vật có thểtương tác với tất cảcác đồvật dùng nút E. Nút F sửdụng để
bật tắt đèn pin trong khi nhấn nút G đểthay pin khi đèn hết năng lượng. Nhân vật
cũng có thểném đồvật bằng các giữnút R, giữcàng lâu thì lực càng mạnh và góc
ném dựa theo góc nhìn camera. Nếu người chơi muốn tạm ngừng trò chơi, họcó
thểbấm nút Esc đểmởgiao diện Pause Menu. Hình 4.2 minh họa các điều khiển
này, cung cấp hình ảnh rõ ràng và trực quan vềbốcục bàn phím.
15

<!-- Page 26 -->
## Trang 26

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.2: Các phím được sửdụng trong The Unseen
4.5
Cốt truyện
Bối cảnh trò chơi diễn ra vào năm 1974, sau sựđiều tra gay gắt của truyền thông
vềcác thí nghiệm MKUltra thực hiện bởi CIA, hàng loạt cơ sởnghiên cứu bịtiêu
hủy nhằm tránh phát giác. Alan, một nhà báo tựdo đã theo đuổi các đầu mối cuối
cùng đểđưa thông tin ra ánh sáng. Anh được nhận được tin nhắn mật từmột người
bán thông tin rằng còn một cơ sởnghiên cứu mật dưới vỏbọc trại tâm thần vẫn còn
hoạt động, gần đỉnh Harvard. Murin quyết định tóm lấy manh mối đầy mơ hồnày
và theo chỉdẫn đến cơ sởbí mật này. Tuy nhiên, khi tiến vào bên trong, anh nhận
ra cơ sởđã bịphá hủy hoàn toàn với máu bịkéo lê trên tường và tòa nhà. Một tiếng
động lớn phá ra và Murin nhận ra mình đã bịkẹt bên trong tòa nhà với không lối
ra và cửa sổbịbịt kín bởi thanh sắt. Nhân vật chính bắt đầu hành trình tìm kiếm ra
sựthật bịchôn vùi và thoát ra khỏi đây trước khi nỗi kinh hoàng bắt kịp anh.
4.6
Nhân vật và kẻđịch
Nhân vật chính tên đầy đủlà Alan Murin, là một nhà báo tựdo mới vào hoạt
động trong ngành. Hình 4.3 là model của nhân vật chính ởtrong trò chơi, được
lấy từ"Survivalist character" package [10]. Trong thời điểm phong trào Watergate
bùng nổvà sựphát giác của các thí nghiệm MKULtra, Alan vì muốn nhanh chóng
thăng tiến trong sựnghiệp báo chí nên đã bất chấp nguy hiểm theo đuổi những
tin tức mật của chính phủ. Điều đó đã đẩy anh đến trung tâm cơ sởnghiên cứu
Karlheniz dựa theo nguồn thông tin không rõ ràng. Vì chỉlà người bình thường nên
nhân vật chính không có khảnăng chiến đấu mà phải né tránh quái vật. Ởmỗi màn
chơi, Alan sẽphải đối mặt với một con quái vật có khảnăng và hành vi khác nhau
và chúng bao gồm:
16

<!-- Page 27 -->
## Trang 27

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.3: Model nhân vật Alan Murin ởgóc nhìn thứba.
• The Demon: quái vật đầu tiên nhân vật chính đối mặt. Đây là hậu quảkhi nhà
nghiên cứu Tonen tựtiêm thuốc biến đổi vào bản thân mình và hóa điên, ra
tay phá hủy toàn bộcơ sởnghiên cứu phía trên. Model được sửdụng là một
con quái vật cao lớn, gầy gò với chiếc miệng loe rộng, lấy từpackage quái vật
của Andrii Chykrii [11]. Nó cầm một quảbóng kim loại trên tay phải được sử
dụng làm vũ khí. Vềhành vi, con quái vật sẽđi tuần định kỳtrong màn chơi.
Khi người chơi gây ra tiếng động lớn hoặc bịrơi vào tầm nhìn, Demon sẽđuổi
theo người chơi và sẽkết liễu họnếu bắt được.
Hình 4.4: Model của Demon trong game
Demon được thiết kếvới hai tầm nhìn: một tầm nhìn toàn cảnh và một tầm
nhìn nhận diện. Tầm nhìn toàn cảnh có tầm xa, khá rộng nhưng quái sẽkhông
17

<!-- Page 28 -->
## Trang 28

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
nhận biết người chơi ngay lập tức mà đợi một lúc rồi mới chậm rãi đi đến. Tầm
nhìn nhận diện thì hẹp hơn và chỉởmột khoảng ngắn trước mặt. Tuy nhiên,
tầm nhìn này rất nhạy sẽbáo hiệu ngay khi người chơi tiến vào và khiến quái
đuổi theo họ. Nói cách khác, cách đối phó với con quái vật này là giữkhoảng
cách và né tránh tầm nhìn nhận diện của nó. Một cách khác là người chơi trốn
vào trong các tủđồ. Tuy nhiên, Demon có thểthay đổi hành vi đểchống lại
các hành động này. Nếu đểDemon nhìn thấy người chơi quá nhiều, nó sẽnhận
diện hình ảnh nhân vật dễhơn và thậm chí có thểlôi người chơi ra khi thấy họ
trốn vào tủvà kết liễu họngay lập tức. Khảnăng nhận biết nhân vật tăng lên
với mỗi lần người chơi đi vào tầm nhìn toàn cảnh, khiến quái có thểlao đến
chỗngười chơi ngay lập tức thay vì chờđợi. Hình 4.4 là screenshot của model
quái vật Demon trong trò chơi.
• The Stalker: là con quái vật nhân vật chính phải đối mặt ởmàn chơi thứ2.
Từng là tù nhân mang mã hiệu 07, các thí nghiệm phạm pháp của cơ sởnghiên
cứu đã biến đổi anh ta thành con thú săn mồi khát máu.
Hình 4.5: Model của Stalker trong game.
Dựa vào Hình 4.5, Stalker là một con quái to lớn, có chiếc mũi giống lợn và
da bóng. Model này được lấy từpackage quái vật của Andrii Chykrii [12] Đặc
điểm của nó là Stalker đã bịtước đi thịgiác do các vết thương cũ gây ra bởi
nhân viên bảo vệ. Bù lại, các giác quan khác được phát triển vượt trội. Nếu
người chơi ởquá gần trong một thoáng chốc, Stalker có thểđánh hơi người
chơi và theo dấu họcho đến khi người chơi bịbắt hoặc họrời khỏi tầm ngửi
của nó. Thính giác nhạy bén cũng là một lợi thếkhác. Tiếng chân càng lớn
18

<!-- Page 29 -->
## Trang 29

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
và càng dồn dập, con quái càng hung hăng và tốc độđuổi theo cũng tăng lên.
Hơn thếnữa, Một sốâm thanh sẽkhiến nó kích hoạt trạng thái Ambush, khi
Stalker trởnên tàng hình và không phát ra tiếng bước chân, làm người chơi
khó phát hiện ra sựhiện diện và bịtấn công bất ngờ.
Đểđối phó với nó, người chơi phải liên tục hạn chếâm thanh khi di chuyển
gần quái vật bằng cách cúi người. Họphải biết được các âm thanh tác động
lên quái vật và lợi dụng điều đó như đánh lạc hướng quái bằng cách ném đồ
tạo âm thanh va chạm. Nếu quái ngửi thấy mùi máu, nó sẽđi đến và ăn thi
thểtrong 1 khoảng thời gian. Người chơi cũng có thểtrốn vào các tủđồvà
gầm giường đểtránh sựtruy đuổi của quái. Tuy nhiên, tương tựnhư Demon,
Stalker cũng có thểhọc hỏi từcác hành vi của người chơi. Các âm thanh ném
đồbịbỏqua nếu Stalker nghe thấy chúng quá nhiều lần. Tuy không thểthấy
người chơi trốn vào, Stalker vẫn có thểngửi mùi họởtrong. Nếu người chơi
trốn trong tủquá nhiều lên khiến Stalker quen mùi của họ, nó có thểphá chỗ
trốn và lôi người chơi ra ngoài, kết liễu họngay lập tức.
4.7
Màn chơi
Các màn chơi trong "The Unseen" là các màn chơi liền mạch, tuyến tính để
người chơi dễhiểu và đi theo. Khi người chơi hoàn thành hết chỉdẫn và nhiệm vụ
chính của màn hiện tại, họcó thểđi đến vịtrí chỉđịnh và tiến tới màn tiếp theo.
Mỗi màn chơi tương đương một khu vực trong cơ sởnghiên cứu và thiết kếdựa
theo quái vật hoạt động ởđó :
Trại tâm thần: là màn chơi đầu tiên trong tựa game. Trại tâm thần gồm 2 tầng
và một tầng hầm.Hình 4.6 và 4.7 thểhiện sơ đồ2 tầng của cơ sởvà vịtrí các phòng
trong tầng.
19

<!-- Page 30 -->
## Trang 30

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.6: Sơ đồtầng một màn chơi thứnhất
Người chơi có thểdi chuyển tựdo từtầng 1 lên tầng 2 theo qua cầu thang ởđại
sảnh ngay lập tức. Tuy nhiên, một sốphòng quan trọng bịkhóa và phải tìm kiếm
chìa khóa nhất định rải rác quanh màn chơi đểmở. Một sốcác sựkiện ngẫu nhiên
được sắp xếp đểtăng sựđáng sợvà nguy hiểm cho người chơi. Ánh sáng cũng
thường xuyên chập chờn khiến màn chơi càng trởnên khó đoán hơn.
Hình 4.7: Sơ đồtầng hai màn chơi thứnhất
20

<!-- Page 31 -->
## Trang 31

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.8: Sơ đồtầng hầm màn chơi nhất
Mục tiêu của người chơi trong màn này là tìm được các tài liệu quan trọng được
đặt trong các phòng của tầng 1 và 2. Sau đó, họphải tìm được manh mối và suy
đoán ra mã sốmởkhóa cánh cửa sắt ởcuối hành lang tầng 1 bên tay phải dẫn đến
tầng hầm. Hình 4.8 là sơ đồcủa tầng hầm, nơi người chơi sẽphải tìm một keycard
cấp quyền và khôi phục năng lượng cho thang máy. Vì quái của màn chơi một là
Demon có tầm nhìn rộng và khá xa, đây là màn chơi thiết kếkhông gian rộng nhất
cho phép người chơi di chuyển và chạy trốn vào các chỗnấp dễdàng. Một điểm
nữa là em thiết kếthêm nhiều phòng và đặt nhiều vật cản xuyên suốt các hành lang
các tầng, cho phép người chơi nép vào tránh tầm nhìn quái vật.
Nhà giam ẩn: sau khi di chuyển thang máy xuống, người chơi sẽtiếp cận với
nhà giam ẩn của cơ sởnghiên cứu. Hình 4.9 là sơ đồthiết kếcủa màn chơi. Nhà
giam có không gian khép kín và diện tích nhỏhơn nhiều so với màn chơi đầu tiên.
Thêm vào đó các hành lang cũng hẹp hơn và phòng được đặt cách xa nhau. Hai
lớp bao gồm đại sảnh và tầng nhà giam chỉnối với nhau bằng một cầu thang hẹp,
khiến việc di chuyển giữa hai khu vực lớn càng khó khăn hơn. Điều này tạo lợi thế
cho quái vật màn hai là Stalker khi nó không có tầm nhìn nhưng nhạy cảm với mùi
và âm thanh. Nhân vật người chơi phải di chuyển cẩn thận giữa các phòng đểlàm
giảm nguy cơ chạm trán quái vật.
21

<!-- Page 32 -->
## Trang 32

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.9: Sơ đồmàn chơi thứhai
Điểm đặc biệt là màn chơi được đặt thêm các điểm FoodSource. Nếu Stalker ở
trạng thái theo dấu đến lại gần các điểm này, nó sẽbắt đầu vào trạng thái ăn và bỏ
qua việc truy đuổi người chơi trừkhi nghe được âm thanh lạ. Các điểm xác này sẽ
rơi vào đếm ngược sau khi bịăn trong 1 khoảng thời gian dài. Đây là cách đểngười
chơi chống lại cơ chếngửi mùi của Stalker nhưng không thểhoàn toàn loại bỏnó.
Ánh sáng trong màn chơi được đặt ổn định đa phần thời gian. Ngược lại sốlượng
sựkiện ngẫu nhiên tăng lên và chúng gây nhiều tiếng động hơn, nhắm tới dẫn dụ
quái vật tới chỗngười chơi.
4.8
UI
Ởmàn hình chính, người chơi có quyền lựa chọn giữa lựa chọn save file có sẵn
hoặc bắt đầu game mới. Nếu người chơi đã có sẵn savefile, lựa chọn continue sẽ
hiện lên cho phép họchạy save file gần nhất. Settings sẽmởlên bảng điều khiển
cho phép chỉnh sửa các thông sốgame. Cuối cùng là exit game sẽthoát ứng dụng
ra ngoài. Bốcục của màn hình được trình bày ởhình 4.10
22

<!-- Page 33 -->
## Trang 33

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.10: UI của Main Menu
Hình 4.11: Màn hình Loading
Khi người chơi bắt đầu, màn hình loading sẽchạy thông báo cho người chơi về
tiến độload. Thông tin cơ bản của màn chơi cũng được hiển thịnhư tên màn chơi,
thông tin cơ bản cùng một sốtip nhất định. Hình 4.11 biểu diễn các sắp xếp của
thông tin trên màn hình.
23

<!-- Page 34 -->
## Trang 34

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Hình 4.12: Mô hình HUD
Màn hình HUD được thiết kếtối giản và trực quan nhằm tối ưu hóa trải nghiệm
nhập tâm của người chơi vào không gian tựa game. Các yếu tốhình ảnh sẽđược
giấu đi khi thông tin của nó không cần hiển thị. Thậm chí, toàn bộHUD có thể
được ẩn đi khi cần thiết, khiến người chơi như hòa làm một với hoàn cảnh nhân vật
chính. Hình 4.12 biểu diễn vịtrí của các thông tin hiển thịtrên màn hình. Chúng
bao gồm :
Chỉdẫn nhiệm vụ: Mỗi khi người chơi nhận được, tiếp tục diễn biến hoặc hoàn
thành một nhiệm vụ, một dòng chỉdẫn hiện ra thông báo cho họrõ ràng hành động
vừa xảy ra. Dòng thông báo này sẽbiến mất sau vài giây đểkhông làm cản trởtầm
nhìn.
Đèn pin : Năng lượng còn lại trên đèn pin sẽđược hiển thịởgóc phải trên cùng
của HUD khi người chơi bật đèn. Dòng hiển thịsốlượng pin còn lại sẽđặt ngay
dưới biểu tượng đó. Màu sắc của biểu tượng cũng thay đổi dựa theo mức năng
lượng, giúp người chơi dễnhận biết tình trạng của đèn như trong hình.4.13.
Hình 4.13: Biểu diễn năng lượng của đèn pin
Biểu diễn vật ném : Một biểu tượng sẽhiện thịđồvật đang cầm trên tay của
người chơi. Nếu họkhông cầm đồhoặc ném đồđi, biểu tượng sẽbiến mất và xuất
hiện lại khi người chơi nhặt vật ném khác.
24

<!-- Page 35 -->
## Trang 35

CHƯƠNG 4. THIẾT KẾTRÒ CHƠI
Lời thoại : Lời thoại của nhân vật được kích hoạt bởi các sựkiện hoặc hành
động nhất định. Những lời này sẽgiúp cho người chơi biết một sốthông tin về
cốt truyện, cảnh báo người chơi hoặc được ra gợi ý cho nhiệm vụ. Ô lời thoại này,
tương tựnhư chỉdẫn sẽbiến mất sau khoảng vài giây đểngười chơi đọc thông tin.
Stamina: Thanh stamina biểu thịlượng thểlực hiện đang có của nhân vật. Khi
người chơi chạy, nó sẽhiển thịra và bòn rút dần cho đến khi cạn kiệt. Thanh thông
tin này sẽbiến mất một khi stamina đã hồi đầy.
25

<!-- Page 36 -->
## Trang 36

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
5.1
Tổng quan kỹthuật
The Unseen là một trò chơi kinh dịsinh tồn với đồhọa 3D chân thực, được phát
triển trên Unity 2022 đểtận dụng ngôn ngữC# cho viết các cơ chếcốt lõi và các
công cụhỗtrợhiệu ứng và animation của Unity. Trò chơi dựtính thửnghiệm trên
máy test với cấu hình bao gồm :
• Hệđiều hành Window 10
• Chip Intel Core i7-10750H
• Bộnhớtrong Ram 16GB
• Dung lượng trống trong khoảng 100GB.
• Card đồhọa: NVIDIA GeForce GTX 1650
Dựa vào các thửnghiệm và dung lượng trò chơi, các cấu hình yêu cầu cần thiết tối
thiểu như:
• Bộnhớtrong Ram 8GB trởlên
• Dung lượng trống trên 30GB.
• Các hệđiều hành máy từWindow 10 trởlên
5.2
Thiết kếkiến trúc
5.2.1
Lựa chọn kiến trúc phần mềm
Đối với các trò chơi, đặc biệt là các trò chơi phát triển trên Unity, kiến trúc phần
mềm thường được sửdụng là Component Base. Kiến trúc Component Base là một
phương pháp phổbiến tập trung vào việc tổchức trò chơi thành các thành phần độc
lập đểtăng tính linh hoạt và khảnăng tái sửdụng, thay vì sửdụng các cấu trúc kế
thừa truyền thống. Các điểm chính của kiến trúc này bao gồm:
• GameObject: Trong Unity, GameObject là các viên gạch xây lên các hệthống
lớn trong màn chơi và tổng thểtựa game. Nó đóng vai trò là một thực thểhay
một container rỗng đểtùy ý thêm vào các thành phần (Component) chỉđịnh
hành vi và dữliệu GameObject, nhằm đưa ra chức năng cụthểcho đối tượng.
• Component : là các khối chức năng mô-đun có thểđược đính kèm vào GameOb-
ject. Chúng biểu thịhành vi, thuộc tính hoặc dữliệu phải có ởGameObject.
Mỗi thành phần sẽchứa logic cho một chức năng cụthểnhư hình ảnh, môi
trường vật lý, âm thanh hoặc lệnh. Unity có tích hợp nhiều thành phần có sẵn
đểphục vụcho quá trình phát triển trò chơi. Tuy nhiên, người dùng cũng được
26

<!-- Page 37 -->
## Trang 37

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
phép tạo các thành phần tùy chỉnh thông qua viết mã lệnh. Những thành phần
này sẽthường kếthừa thành phần MonoBehaviour nhưng người viết tùy ý điều
chỉnh sang các lớp khác hoặc tựviết. Điều này cho phép mởrộng hành vi và
khảnăng tương tác của các GameObject phù hợp với tựa game cần phát triển
Trong The Unseen, kiến trúc Component Based được áp dụng đểquản lý tổchức
các đối tượng trong các scene, bao gồm các asset ẩn. Một sốhệthống quan trọng
bao gồm:
• Player: xửlý các di chuyển, trạng thái camera và nhận diện đểtương tác với
các đồvật khác nhau.
• Quái vật: di chuyển trong màn chơi, các hành vi đặc trưng của từng loại quái
và cách chúng giao tiếp, định vịngười chơi.
• Môi trường: xửlý các âm thanh của màn chơi, xửlý và thêm tính động cho
ảnh sáng, thay đổi các thành phần đối tượng sựkiện.
5.2.2
Thiết kếtổng quan
Hình 5.1: Biểu đồphụthuộc gói
27

<!-- Page 38 -->
## Trang 38

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Sơ đồgói hình 5.1 minh họa kiến trúc của trò chơi The Unseen, làm nổi bật sự
tương tác giữa các gói thành phần khác nhau. Hệthống được chia chi tiết bao gồm:
• Gói ScrpitableObject: mục đích của gói là lưu trữcác dữliệu thông qua Script-
ableObject. Các dữliệu được duy trì cốđịnh xuyên suốt game và là nền tảng
đểgame có thểtruy cập thông tin đối tượng dễdàng và nhanh chóng.
• Gói Sound: chứa các lớp điều khiển âm thanh trong game. Chúng không chỉ
điều khiển âm nhạc, điều chỉnh âm lượng môi trường mà còn phân loại âm
thanh và đưa ra vịtrí chính xác được phát ra.
• Gói Objective: là gói điều khiển hệthống chỉdẫn và nhiệm vụtrong game. Nó
cũng đồng thời quản lý các sựkiện gắn với diễn biến nhiệm vụvà kích hoạt
chúng.
• Gói Interact Object: chứa các vật phẩm có thểtương tác được trong môi trường
và các sựkiện khi người chơi tương tác với chúng.
• Gói Level: kiểm soát các yếu tốvà thông tin trong quá trình chơi. Chúng có
thểgồm vịtrí quái với nhân vật, thời gian người chơi tương tác với vật thể,
quái vật có thểnhìn thấy người chơi không,... Gói cũng quản lý cảcác đối
tượng trong màn chơi như các điểm quan trọng hay chỗăn của quái vật.
• Gói Monster: Điều khiển hành vi của các quái vật trên bản đồtừdi chuyển
đến tấn công, theo dõi, mai phục và kết liễu người chơi.
• Gói Player: Chứa các lớp điều khiển hành vi của người chơi như di chuyển,
nhảy, ẩn nấp,... và các lớp thu thập thông tin môi trường cho nhân vật.
• Gói UI: dùng hiển thịcác thông tin người chơi như thểlực, sốlượng pin còn
lại cũng như các yếu tốquan trọng như thông báo, lời thoại nhân vật,.. Gói còn
quản lý các giao diện của màn hình chính và màn hình hiển thịsave file.
• Gói Manager: đây là gói kiểm soát trạng thái tổng thểcủa game và các yếu tố
thông tin toàn cục của người chơi. Trạng thái game sẽquyết định điều khiển
người chơi, trạng thái quái vật và cảcách vận hành của một sốhệthống UI.
5.2.3
Thiết kếchi tiết gói
Thiết kếchi tiết gói Scriptable Object : Hình 5.2 biểu diễn các lớp trong gói
Scriptable Object. Đầu tiên là các Scriptable Object lưu trữdữliệu.
• SceneInfoSO: lưu trữthông tin của các màn chơi như tên của scene, tên màn
chơi, nội dung miêu tả,...
• ObjectiveListSO: chứa tên và thông tin nhiệm vụcủa màn chơi hướng tới.
28

<!-- Page 39 -->
## Trang 39

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
• SerializationSettingSO: quản lý thông tin đường dẫn file của game và thông
tin mã hóa dữliệu.
• SoundSO: chỉđịnh thông tin của âm thanh được chạy trong game như phân
loại hiệu ứng hay âm nhạc, tác động âm thanh tới môi trường, độvang, ...
Phần còn lại là các lớp GameEvent và GameEventListener, thuộc vềhệthống
truyền tín hiệu. Trong đó, các lớp GameEvent là bên tín hiệu phát ra từbên gửi
với tên riêng biệt. Khi đó các đối tượng được gắn GameEventListener có cùng tên
và loại tín hiệu sẽgiao tiếp với nó và kích hoạt các sựkiện trong game thông qua
UnityEvent mà không cần liên kết chặt chẽgiữa các đối tượng. Chi tiết vềcác lớp
này sẽđược em nói tới trong phần 6.
Hình 5.2: Gói Scriptable Object
Thiết kếchi tiết gói Objective: Hình 5.2 biểu diễn các lớp trong gói Objective.
Objective Manager chứa danh sách các nhiệm trong màn chơi hiện tại và các sự
kiện gắn với chúng. Objective Trigger sẽkích hoạt chỉdẫn hệthống nhiệm vụ
như thêm nhiệm vụmới, hoàn thành nhiệm vụhoặc tiếp diễn nhiệm vụdanh dở
khi người chơi tương tác với các đối tượng được nó gắn vào trong game. Các đối
tượng này khá đa dạng bao gồm các BoxCollider hoặc các vật phẩm tương tác. Còn
Objective Event là các đối tượng gắn với một nhiệm vụnhất định và sẽkích hoạt
khi nhận tính hiệu báo từnhiệm vụtương ứng khi hoàn thành.
Thiết kếchi tiết gói Sound: Mối quan hệgiữa các gói trong lớp Sound thểhiện ở
hình 5.4. AudioManager sẽquản lý tất cảâm thanh trong game cảâm nhạc và hiệu
ứng một lần. NaturalSound là lớp quản lý các âm thanh cốđịnh của môi trường,
liên tục phát ra âm thanh khi tới gần. Gói cũng có interface IHear cho phép tất cả
29

<!-- Page 40 -->
## Trang 40

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.3: Gói Objective
các đối tượng kếthừa từnó có thểnghe được và phản ứng với âm thanh quản lý bởi
AudioManager.
Hình 5.4: Gói Sound
Thiết kếchi tiết gói Interact Object: InteractObject là tập hợp các lớp đối tượng
có thểtương tác được bởi người chơi hoặc quái vật. Như hình 5.5 biểu diễn, các
lớp này đều kếthừa hàm từInteractable. Các lớp đối tượng của gói có thểphân ra
thành 4 loại:
• Các đối tượng tài liệu: đối tượng thuộc các lớp Document, Note và Picture lưu
trữthông tin sẽhiển thịtrên màn hình người chơi khi tương tác. Các vật thể
này có thểđược tương tác vô sốlần.
• Item: Đây là các đối tượng nhặt được và sẽbịphá hủy sau khi tương tác, bao
gồm lớp Battery, Key và Collectible. Battery sẽtăng sốlượng pin lên trong
khoảng 1-3 viên. Collectible là các vật phẩm cần thu thập phục vụnhiệm vụ.
30

<!-- Page 41 -->
## Trang 41

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Cuối cùng, Key là chìa khóa giúp mởcác cánh cửa dẫn đến khu vực mới trong
màn chơi.
• One time interact: loại vật thểnày có một điều kiện đặc biệt mà sau khi đáp
ứng sẽloại bỏkhảnăng tương tác với nó. Tuy nhiên vật thểkhông biến mất
như vật phẩm nhặt. Ví dụPower Signal là các công tắc năng lượng trong màn
chơi, kích hoạt các điều kiện như ánh sáng và đồdùng điện. MetalDoor là hệ
thống cánh cửa sắt yêu cầu mật khẩu sốthay vì chìa khóa thông thường, sau
khi mởra sẽkhông thểtương tác thêm được.
• Special Object: là các vật phẩm phục vụcơ chếngười chơi. Chúng bao gồm
(i) Telephone sửdụng làm điểm lưu trữtiến trình trò chơi, (ii) Hidingspot là
các vịtrí người chơi có thểẩn nấp vào bên trong, (iii) Door, hệthống các cánh
cửa chia các khu vực trong game.
Hình 5.5: Gói Interact Object
Thiết kếchi tiết gói Level: Dựa theo hình 5.6, lớp LevelManager quản lý các
thông tin của màn chơi như vịtrí quái vật so với người chơi, thời gian quái ởgần
người chơi,... Những thông tin này hỗtrợvai trò chỉđạo cho quái vật hành động
dựa vào hoàn cảnh hiện tại của màn chơi. Thông tin vềhệthống này sẽđược em
trình bày chi tiết ởphần 6. Level chứa các thông tin của màn chơi hiện tại mà lớp
manager truy cập tới đểkiểm soát. FoodSource là các điểm vịtrí đặc biệt, ảnh
hưởng tới hành vi của quái vật khi tới gần. Bên cạnh đó, gói còn chứa các lớp
Trigger đảm nhiệm việc quản lý các sựkiện diễn ra trong màn chơi.
31

<!-- Page 42 -->
## Trang 42

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
• TriggerAnimation sẽkích hoạt sựkiện bảo gồm cảhoạt ảnh và âm thanh.
• TriggerHint là các sựkiện đưa ra gợi ý hỗtrợcho người chơi trong quá trình
giải đốhoặc chạy trốn.
• TriggerScene sẽkích hoạt chuyển màn chơi, thường sau khi người chơi đã
hoàn thành hết nhiệm vụcủa màn hiện tại.
Hình 5.6: Gói Level
Thiết kếchi tiết gói UI: Hình 5.7 biểu diễn các mối quan hệcác thành phần
trong gói. Trong đó, UICanvas đóng vai trò làm khung đểcác UI khác kếthừa. Mỗi
UI sẽsửdụng cho một trang thái của game, cho phép dễdàng chuyển giao giữa các
giao diện khác nhau trong quá trình chơi mà không bịphụthuộc.
• UIGameplay: là màn hình HUD, hiển thịcác thông tin của người chơi.
• UIHiding: hiện lên khi người chơi trốn trong tủđồhoặc gầm giường.
• UIKeypadInput: hiện lên bảng nhập mã sốkhi người chơi tương tác với khóa
điện tử.
• UIPauseMenu: hiện thịmenu chờkhi trò chơi tạm dừng.
• UISaveLoad: hiển thịmàn hình lựa chọn lưu tiến trình game khi người chơi
tương tác với các điểm lưu trữ.
• UIInvestigate: hiển thịcác thông tin khi người chơi nhặt được tài liệu hoặc
hình ảnh manh mối.
• UIGameOver: màn hình kết thúc khi người chơi bịquái vật bắt được.
32

<!-- Page 43 -->
## Trang 43

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.7: Gói UI
UIManager sẽquản lý tất cảcác UICanvas này, cho chúng hiện ra tương ứng với
trạng thái hiện tại của trò chơi. Riêng MenuController là lớp riêng đểđiều khiển các
chức năng màn hình chờđầu game và một sốchức năng của màn hình PauseMenu.
Thiết kếchi tiết gói Player: được thểhiện ởhình 5.8. Gói bao gồm hai lớp chính:
lớp FirstPersonController kiểm soát điều khiển các yếu tốnhân vật như di chuyển,
cúi người, trạng thái thểlực, góc quay camera... và PlayerInteract giúp người chơi
tương tác với các vật phẩm trong trò chơi. Ngoài ra, PlayerVision giúp xác định các
vật thểcó trong tầm nhìn của người chơi, kiểm tra xem liệu họcó đang nhìn thấy
quái vật không.
Hình 5.8: Gói Player
33

<!-- Page 44 -->
## Trang 44

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Thiết kếchi tiết gói Monster: Đây là gói phức tạp nhất của trò chơi, được biểu
diễn qua hình 5.9. Tất cảquái vật trong game được điều khiển bởi một lớp Con-
troller riêng kiểm soát hành vi của quái thông qua một hệthống StateMachine. Ví
dụquái vật Stalker sẽđiều khiển bởi StalkerController và có hệthống StateMachine
StalkerState của riêng nó. Các lớp Controller này đều kếthừa các hàm cơ bản từ
lớp MonsterController. Ngoài ra, gói còn có các lớp đóng vai trò là các giác quan
cho quái vật.
• DetectTouch: giúp quái tương tác với một sốđồvật chỉđịnh khi chúng ởtrong
tầm.
• MonsterSensor: kiểm soát khoảng cách mà khi người chơi đi vào sẽbịquái
bất được.
• FieldOfView: đóng vai trò là con mắt cho quái vật đuổi theo người chơi. Cùng
một quái vật có thểgắn nhiều tầm nhìn tùy chỉnh với độtùy chỉnh khác nhau
đểphân biệt cảkhoảng cách với quái vật và độrõ ràng của hình ảnh nhân vật.
Hình 5.9: Gói Monster
Thiết kếchi tiết gói Manager: Biểu diễn ởhình 5.10, lớp chính của gói là Game-
Manager, quản lý trạng thái của trò chơi, thông tin của scene hiện tại và các thông
sốcủa người chơi như vật phẩm thu lượm, sốlượng pin và các chìa khóa đang có.
SceneLoader sẽlấy thông tin scene từGameManager yêu cầu chuyển đến màn chơi
chỉđịnh. SceneTool là lớp static phục vụcho việc đồng nhất quá trình load dữliệu,
tạo màn chơi với hiển thịUI, đảm bảo trò chơi không bịlỗi.
34

<!-- Page 45 -->
## Trang 45

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.10: Gói Manager
5.3
Thiết kếchi tiết
Dưới đây em sẽtrình bày thiết kếcủa một sốlớp quan trọng:
Lớp MonsterController:
Hình 5.11: Lớp MonsterController
Được thiết kếnhư một lớp cơ sở, MonsterController cung cấp khung cơ bản
cho tất cảquái vật trong trò chơi, biểu diễn trong hình 5.11. Lớp này quản lý các
biến chung như phân loại quái vật MonsterType, trạng thái chung chuyển động
MonsterMotion và vịtrí của quái vật cũng như gán biến thành phần hoạt ảnh và
35

<!-- Page 46 -->
## Trang 46

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Nashmesh. Vềcác hàm, lớp có các hàm điều khiển hoạt ảnh và di chuyển cơ bản
như. Quan trọng nhất của lớp này là các hàm virtual phản ứng với môi trường (Các
hàm bắt đầu bằng React) và các biến ghi nhớ. Chi tiết vềnhững hàm và biến này
sẽđược em phân tích ởphần 6.
Lớp IState: StateMachine là cấu trúc lớp kếthừa sửdụng một sốlượng lớp
trạng thái (state) nhất định đểquản lý hành vi của loại đối tượng nó chỉđịnh tới.
Đối tượng sẽchỉởtrong một trạng thái ởthời điểm bất kỳvà chỉlogic trong
trạng thái đó được áp dụng. Trong trò chơi, các trạng thái đều được kếthừa từlớp
interface IState. Đây là một lớp đặc biệt trong Unity chỉđịnh tới một lớp kếthừa
từMonsterController ( ký hiệu T). Nó xác định các hành động thực hiện khi trạng
thái bắt đầu, cập nhật hoặc kết thúc của đối tượng lớp kếthừa đó. Một lớp state sẽ
chỉdùng cho quái được khai báo từđầu, nghĩa trạng thái Idle của quái vật A sẽlà
một lớp khác biệt với trạng thái Idle của quái vật B.
Hình 5.12: Lớp IState
Các trạng thái cơ bản của quái vật bao gồm:
• Idle: trạng thái mặc định của quái. Quái sẽđứng yên quan sát trong một thời
gian.
• Patrol: quái vật sẽđi tới một vịtrí ngẫu nhiên.
• Search: quái vật đi kiểm tra tới một vịtrí nghi ngờdo âm thanh hoặc hình ảnh
• Hunting: quái vật phát hiện ra người chơi và truy đuổi họ.
• Killing: trạng thái sau khi bắt được người chơi. Quái vật chạy hoạt ảnh kết liễu
họ.
• Tracking: trạng thái riêng của Stalker, kích hoạt khi người chơi vào trong tầm
ngửi đủlâu. Nếu tìm được, quái chuyển sang Follow. Nếu không, quái sẽvề
trạng thái mặc định
• Follow: đi tới vịtrí mùi tìm thấy rồi quay lại trạng thái Tracking.
• Feeding: trạng thái riêng của Stalker, kích hoạt nếu quái tìm thấy các điểm đặc
36

<!-- Page 47 -->
## Trang 47

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
biệt khi đang trong trạng thái Tracking. Nó sẽtới điểm đó và kích hoạt hoạt
ảnh chỉđịnh.
Lớp StalkerController: kếthừa từMonsterController, lớp này điều khiển các
hành vi của quái vật Stalker. Theo thiết kế, con quái vật này bịtước đi thịgiác
nhưng khứu và thính giác được nâng cấp. Lớp cũng được khai báo các biến liên
quan tới hình ảnh model cộng với hai hàm ActiveCamo() và ChangeSensor(), giúp
Stalker có khảnăng tàng hình khi nghe được âm thanh nhất định. Danh sách âm
thanh cho các hành động quái vật cũng như khai báo trong các biến SoundSO và
lớp cũng cho điều chỉnh cảâm lượng của tiếng bước chân. Các biến sẽđược điều
chỉnh theo trạng thái này được ghi lại trong biến currentState. Cuối cùng là hàm
RespondToSound() cho phép quái vật phân biệt được các loại âm thanh với nhau,
từđó chuyển đến các trang thái phù hợp.
Hình 5.13: Lớp StalkerController
37

<!-- Page 48 -->
## Trang 48

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Lớp DemonController: kếthừa từMonsterController, lớp này điều khiển các
hành vi di chuyển, theo dấu và tấn công của quái vật Demon. Demon trong thiết kế
có tầm nhìn thịgiác khá phức tạp như Stalker nhưng nó không có khảnăng ngửi
mùi người chơi. Vì thế, lớp controller này tập trung vào phát triển thịgiác của quái
vật, chia tầm nhìn ra nhiều khu vực có mức độnhận diện khác nhau. Nếu người
chơi ởtrong vùng có nhận diện cao nhất, Demon sẽlập tức nhận diện và tấn công
họ. Lớp cũng loại bỏnhiều hàm chức năng hành vi so với Stalker như khảnăng
tàng hình, cúi người và ăn xác.
Hình 5.14: Lớp DemonController
5.4
Xây dựng ứng dụng
5.4.1
Thư viện và công cụsửdụng
Bảng 5.1 chỉra thư viện và các gói công cụ, cung cấp tổng quan công nghệvà
phần mềm được sửdụng trong dựán.
38

<!-- Page 49 -->
## Trang 49

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Mục đích
Công cụ
Địa chỉURL
IDE lập trình
Visual
Studio
2019
https://visualstudio.microsoft.c
om/
Game engine
Unity
2022.3.30f1
https://unity.com/
Thư viện Path
finding
AI
Navigation
1.1.6
https://docs.unity3d.com/Package
s/com.unity.ai.navigation@1.1/ma
nual/index.html
Thư viện
Cinemachine
Cinemachine
2.10.3
https://docs.unity3d.com/Package
s/com.unity.cinemachine@2.10/man
ual/index.html
Thư viện xửlý
hình ảnh
Post Processing
3.4.0
https://docs.unity3d.com/Package
s/com.unity.postprocessing@3.4/m
anual/index.html
Thư viện xửlý
điều khiển
Input
System
1.7.0
https://docs.unity3d.com/Package
s/com.unity.inputsystem@1.7/manu
al/index.html
Bảng 5.1: Danh sách thư viện và công cụsửdụng
5.4.2
Kết quảđạt được
Trò chơi sau khi được build và đóng gói trong Unity có kích thước 3.57 GB.
Trong đó, tài nguyên asset được chia ra gồm mã nguồn có kích thước 465 KB,
phần hình ảnh như model, texture, animation,..có kích thước 12.4 GB và phần âm
thanh chứa kích thước 178 MB. Tổng sốdòng code của game là khoảng 9787 dòng,
chia giữa tổng 88 lớp. Các thông sốnày được biểu diễn trong Bảng 5.2.
Thông số
Sốliệu
Kích thước sản phẩm
3.57 GB
Kích thước hình ảnh
12.4 GB
Kích thước âm thanh
178 MB
Kích thước mã nguồn
465 KB
Sốdòng code
9712
Sốlớp
88
Bảng 5.2: Thống kê thông tin sản phẩm
5.5
Sản phẩm
Sau khi bắt đầu game hoặc tải lại save file, người chơi sẽđược đưa vào màn
chơi. Hình 5.15 miêu tảcác yếu tốmàn hình HUD, trong đó biểu tượng đèn pin
ởbên trên góc tay phải cùng với sốlượng pin ởngay bên dưới nó. Thanh stamina
màu trắng được hiển thịcho biết lượng thểlực còn lại. Ởbên dưới góc trái là biểu
tượng cầm đồ, cho thấy người chơi đang cầm đồvật ném trên tay.
39

<!-- Page 50 -->
## Trang 50

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.15: Màn hình chính gameplay
Hình 5.16 minh họa việc kích hoạt tiến độmàn chơi. Ởđây, chỉdẫn nhiệm vụsẽ
kích hoạt thông báo nhận nhiệm vụmới ởbên trên góc tay trái. Dòng chỉdẫn này
sẽbiến mất sau một thời gian ngắn đểkhông cản trởtầm nhìn người chơi. Ngoài
ra, vì thanh thểlực người chơi đã đầy lại, nó sẽtựẩn đi so với hình 5.15.
Hình 5.16: Nhận nhiệm vụmới
Hình 5.17 biểu diễn chức năng ném đồvật của người chơi. Khi giữnút ném đồ,
một đường quỹđạo sẽhiện ra biểu thịđường đi của vật được ném. Đường quỹđạo
này sẽtính toán từgóc nhìn người chơi, độcao hiện tại của họvà vật cản va chạm.
Ví dụ, camera của người chơi cũng ởthấp vì họđang trong trạng thái cúi người,
khiến quỹđạo ném cũng thấp đi.
40

<!-- Page 51 -->
## Trang 51

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.17: Ném đồvật
Việc nhân vật tương tác với môi trường xung quanh cũng quan trọng trong việc
thực hiện các nhiệm vụcủa màn chơi và khám phá cốt truyện. Hình 5.18 biểu diễn
việc tương tác với vật phẩm ví dụlà chìa khóa đểmởkhóa các tủđồvà khu vực
mới. Thông tin của vật phẩm hiện lên bao gồm tên của đồvật và hành động thực
hiện khi tương tác.
Hình 5.18: Tương tác với chìa khóa
Khi nhân vật nhặt đúng vật phẩm cần tìm, nhiệm vụsẽtựcập nhật và hiện lên
thông báo ởgóc phía trên bên trái màn hình. Nhân vật chính cũng có thểtựđưa ra
thông tin trong ô lời thoại ởgiữa màn hình với mục đích làm rõ các bí ẩn hoặc đưa
ra chỉdẫn cho người chơi thực hiện. Hình 5.19 minh họa chức năng chỉdẫn nhiệm
vụ.
41

<!-- Page 52 -->
## Trang 52

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.19: Cập nhật nhiệm vụvà lời thoại nhân vật
Nếu tương tác với các tài liệu, thông tin của văn bản sẽhiện lên màn hình đểđọc
và tìm hiểu. Một sốloại văn bản khác nhau sẽhiển thịUI khác nhau như tài liệu
tập sẽhiển thịphông màu đen còn các giấy tờđơn sẽhiển thịchữtrên khổgiấy. Họ
có thểthểđóng văn bản hiện tại khi bấm vào nút exit có trên màn hình hoặc bấm
nút tương tác một lần nữa. Hình 5.20 minh họa giao diện của văn bản tài liệu tập.
Hình 5.20: Đọc tài liệu
Khi người chơi nhìn thấy các chỗtrốn như gầm giường và tủđồ, tương tác sẽ
hiện lên là Hide, chỉđịnh đây là vịtrí ẩn nấp. Nếu người chơi trốn, đèn pin họsẽtự
tắt và camera sẽchuyển sang góc quay ẩn nấp như hình 5.21 minh họa.
42

<!-- Page 53 -->
## Trang 53

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.21: Trốn trong tủđồ
Người chơi còn phải mởcác cánh cửa sắt được bảo mật bởi mật mã. Hình 5.22
biểu diễn hình ảnh bảng mã hiện lên khi người chơi tương tác với cánh cửa. Người
chơi trực tiếp nhập sốởtrên màn hình. Nếu gõ sai, màn hình bảng sẽbáo đỏvà có
thểbáo động. Ngược lại, bảng sẽhiện màu xanh và cửa sắt sẽtựđộng mởra.
Hình 5.22: Nhập sốvào bảng mã điện tử
Khi người chơi đi tới các bốt điện thoại cốđịnh trên màn chơi, họcó thểlưu tiến
trình trò chơi bằng các tương tác với nó. Màn hình lưu game sẽhiện lên như hình
5.23. Nếu người chơi đồng ý, màn hình sẽchuyển sang chếđộchờlưu dữliệu trước
khi quay lại màn hình HUD của trò chơi.
43

<!-- Page 54 -->
## Trang 54

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.23: Màn hình lưu tiến trình
Người chơi cũng có thểtạm dừng trò chơi bằng cách nhấn nút điều khiển tương
ứng. Khi đó , menu tạm dừng sẽhiện lên như ởhình 5.24 minh họa. Khi đó, người
dùng có thểthoát ra ngoài màn hình chính, điều chỉnh cài đặt, tải lại save file khác
hoặc tiếp tục quay lại màn chơi.
Hình 5.24: Màn hình tạm dừng game
Nếu người chơi bấm vào load dữliệu, màn hình 5.25 sẽhiển thịcho người chơi
chọn giữa các savefile hiện có. Mỗi save đều có thông tin màn chơi, thời gian lưu
và được sắp xếp từgần đây nhất trởvềtrước. Người chơi cũng có thểxóa các save
file bằng cách chọn savefile rồi nút delete. Nếu không có save file nào được lưu,
dòng thông tin sẽhiện ra thông báo chưa có dữliệu được lưu.
44

<!-- Page 55 -->
## Trang 55

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.25: Màn hình load save file
Hình 5.26 miêu tảhoạt động của quái vật trong màn chơi. Nó sẽđi tuần quanh
map và chuyển đổi giữa hai trạng thái là Idle và Patrol. Vịtrí đi tuần là ngẫu nhiên
và các bước đi của quái vật phát ra tiếng bước chân đểthông báo cho người chơi
nó đang ởgần. Nếu nghe thấy tiếng động, quái vật sẽphản ứng lại theo logic của
riêng loại quái vật đó.
Hình 5.26: Quái vật trong màn chơi
Vềquái vật Stalker, nó có thêm một sốtrạng thái đặc biệt. Hình 5.27 minh họa
chức năng đánh hơi. Khi người chơi ởgần nó quá lâu, Stalker sẽcúi thấp người và
chuyển sang tư thếđánh hơi họ. Sau đó, nó sẽtừtừđi theo dấu mùi cho đến khi họ
đi ra khỏi tầm hoặc bịđánh lạc hướng.
45

<!-- Page 56 -->
## Trang 56

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.27: Quái vật ngửi mùi người chơi
Hình 5.28 lại minh họa trạng thái độc nhất của Stalker. Khi nghe một sốtiếng
động nhất đinh, da Stalker sẽtrởnên trong suốt và bước chân không còn phát ra
tiếng. Điều yếu duy nhất của trạng thái này là quái vật sẽđi rất chậm nên người
chơi có thểđi ra xa khỏi quái vật nếu họcẩn thận. Hình ảnh của quái vật cũng phản
lại ánh sáng nên đèn pin là vật dụng tối quan trọng đểphát hiện ra quái vật.
Hình 5.28: Quái vật tàng hình
Nếu đểnhân vật bịbắt, quái vật sẽkích hoạt hoạt ảnh tấn công như trong hình
5.29. Một cutscene sẽđược chạy biểu diễn việc nhân vật bịtấn công và kết liễu,
thay đổi tùy theo loại quái vật hiện tại. Khi vào trạng thái này, điều khiển nhân vật
sẽbịkhóa lại và các chức năng của trò chơi cũng sẽkhông thểthực hiện được.
46

<!-- Page 57 -->
## Trang 57

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Hình 5.29: Quái vật tấn công người chơi
Cuối cùng, màn hình kết thúc màn chơi hiện lên. Người chơi có thểquay lại
menu chính hoặc load lại save file gần nhất. Lưu ý nếu như người chơi không có
savefile nào hợp lệtrong hệthống, nút Retry sẽbịmờđi và không thểtương tác
được.
Hình 5.30: Màn hình Game Over
47

<!-- Page 58 -->
## Trang 58

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
5.6
Kiểm thử
Kiểm thửtương tác với vật phẩm: Chức năng tương tác rất quan trọng trong
quá trình trải nghiệm chơi của người dùng. Trong sốcác đồvật và item, em lấy
kiểm thửvới các cách làm đại diện do chúng có sốlượng tương tác nhiều nhất.
Kiểm thử
Cách thực hiện
Đầu ra mong đợi
Kết
quả
thực tế
Tương tác cơ
bản
Người chơi đứng
gần một cánh cửa
không bịkhóa và
nhấn nút tương tác
Hiển thịhành động
"Open" nếu cửa đang
đóng và "Close" nếu
như đang mở. Khi
nhấn nút thì cánh cửa
thực hiện hoạt ảnh
tương ứng.
Pass.
Tương tác khi
cửa khóa
Người chơi đứng
lại gần cửa bịkhóa
và nhấn nút tương
tác khi không có
chìa khóa đúng
Hiển thịdòng chữ
"Locked" thông báo
người chơi không thể
mởcửa. Khi nhấn nút
thì âm thanh đạp cửa
sẽphát ra.
Pass.
Tương tác với
chìa khóa
Người chơi đứng
lại gần cửa bịkhóa
và nhấn nút tương
tác
khi
có
chìa
khóa đúng
Hiển thịdòng chữ
"Unlocked" thông báo
người chơi có thểmở
khóa. Khi nhấn nút thì
âm thanh vặn chốt sẽ
phát ra tương ứng với
cửa mởkhóa.
Pass.
Bảng 5.3: Kiểm thửchức năng tương tác với cửa
48

<!-- Page 59 -->
## Trang 59

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Kiểm thửchức năng saveload: Đây là chức năng quan trọng do nó liên quan
nhiều thành phần và dữliệu trò chơi. Việc kiểm thửchức năng này đảm bảo ổn
định tiến trình game của người chơi được lưu thành công, đặc biệt cho các bản mở
rộng sau này.
Kiểm thử
Cách thực hiện
Đầu ra mong đợi
Kết
quả
thực tế
Tương tác với
điểm lưu trò
chơi
Tương tác với vịtrí
lưu chỉđịnh (bốt điện
thoại)
Hiển thịcửa sổlựa chọn.
Người chơi sẽnhận được
lời thoại thông báo không
thểlưu game. khi quái ở
quá gần.
Pass.
Đồng ý lưu
dữliệu game
Khi ởtrong cửa sổlựa
chọn, người chơi chọn
lưu dữliệu
Trò chơi chuyển sang màn
hình chờcho đến khi ghi
xong dữliệu. Sau khi lưu
xong sẽtựđộng đưa người
chơi vềmàn hình HUD.
Pass.
Từchối lưu
dữliệu game
Khi ởtrong cửa sổlựa
chọn, người chơi chọn
không lưu dữliệu
Trò chơi tựđộng đưa người
chơi vềmàn hình HUD.
Không có dữliệu nào được
ghi ra
Pass.
Load dữliệu
game
Vào
trong
Savefile
menu thông qua màn
hình chính hoặc màn
hình chờ. Chọn một
savefile
bất
kỳ
và
chọn load
Game chuyển sang màn
hình loading với các thông
tin của màn chơi đó. Nhân
vật được đưa vào đúng màn
chơi, với đúng tiến độvà vị
trí lúc lưu.
Pass.
Bảng 5.4: Kiểm thửchức năng lưu dữliệu
49

<!-- Page 60 -->
## Trang 60

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
Kiểm thửlogic AI của quái vật: Em tập trung đi sâu vào kiểm thửmột sốlogic
chung của lớp cha mà tất cảquái vật sẽđược thiết kếdựa trên.
Kiểm
thử
Cách thực hiện
Kết quảmong đợi
Kết
quả
thực
nghiệm
Thịgiác
Dùng quái vật De-
mon, tiến hành thử
nghiệm hai lần. Lần
thứnhất cho nhân vật
người chơi xuất hiện
trước mặt quái vật.
Lần thứhai, người
chơi sẽxuất hiện một
quãng xa trước mặt
quái vật
Quái vật sẽnhận diện
ngay lập tức khi nhân
vật
ở
khoảng
nhỏ
ngay trước mặt. Khi
nhân vật ởxa, nó sẽ
chỉcúi người và di
chuyển từtừđến vịtrí
thấy người chơi
Pass.
Khứu
giác
Dùng với quái vật
Stalker,
điều
khiển
nhân vật người chơi
ởgần quái vật trong
vòng vài giây
Stalker sẽkích hoạt
hoạt trạng thái theo
dấu người chơi. Sau
lần thực hiện hành vi
ngửi, nó sẽđi theo
người chơi cho đến
khi họđi ra khỏi tầm.
Pass.
Nhận
diện âm
thanh
do
đồ
ném
Thực hiện ném đồvật
đến vịtrí gần quái vật.
Đảm bảo các biến học
hỏi đều đang ởgiá trị
mặc định
Quái vật sẽnghe được
tiếng động va chạm và
thực hiện hành vi theo
đúng chức năng
Pass.
Tấn
công
người
chơi
Điều khiển nhân vật
tới gần quái vật cho
đến
khi
nhân
vật
chạm vào sensor
Quái vật sẽrời khỏi
trạng thái hiện tại và
kích hoạt hoạt ảnh
tấn công người chơi.
Người chơi không thể
điều khiển trò chơi
trong giai đoạn này.
Pass.
Bảng 5.5: Kiểm thửcác hành vi của quái vật
50

<!-- Page 61 -->
## Trang 61

CHƯƠNG 5. THỰC NGHIỆM VÀ ĐÁNH GIÁ
5.7
Triển khai
Hệthống được thiết kếđểtriển khai trên hệđiều hành Window. Sau khi được
build và đóng gói, nó sẽchứa ởbuilds folder. Người chơi có thểbấm vào file .exe
chứa trong game folder. Các thông sốyêu cầu của máy đểtối ưu hóa quá trình thử
nghiệm. như sau:
• Có bộvi xửlý Intel Core i7-10750H đủđểxửlý hình ảnh và hiệu ứng.
• Hệđiều hành Window 10 64-bit trởlên giúp đảm bảo tính ổn định và hiệu
suất cao trong suốt quá trình xây dựng và thửnghiệm..
• RAM cần ít nhất 8GB đểcung cấp đủkhông gian bộnhớ. Khuyến khích 16GB
đảm bảo cho phần mềm chạy mượt mà.
• Đồhọa: NVIDIA GeForce GTX 1650 hoặc các phiên bản sau.
51

<!-- Page 62 -->
## Trang 62

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
6.1
Hệthống hành vi nâng cao
6.1.1
AI Director
Trong các trò chơi sinh tồn kinh dị, việc cân bằng sựkhó đoán và đáng sợtrong
gameplay là tối quan trọng. Nó không chỉbao gồm vềviệc duy trì nỗi sợthường
trực mà còn phải điều tiết cho họcác quãng nghỉđểcảm giác sợhãi không trở
thành chán nản. Hơn nữa, việc đối mặt thường xuyên với cùng một quái vật giống
hệt nhau qua nhiều lần chơi sẽkhiến giảm đi độhứng thú vềchúng, đôi lúc tăng
lên cảm giác khó chịu, nhất với những người mới thửnghiệm chơi. Đểgiải quyết
các vấn đềnày, em đã kết hợp sửdụng hệthống State Machine với một hệthống
AI kiểm soát màn chơi tựtạo, gọi là Director AI.
Hình 6.1 biểu diễn các thông sốtùy chỉnh cho AI Director. Hệthống AI Direc-
tor xoay quanh chỉsốẩn Fear. Fear là một biến theo dõi trong lớp chạy từ0 đến
100. Director sẽhoạt động theo chu kỳvòng lặp giữa các khoảng đợi bằng Time-
BetweenIncrement. Vào đầu mỗi chu kỳ, nếu người chơi đang ởxa quái vật và chỉ
sốFear không đạt tới chỉsốyêu cầu FearPassiveLevel, Director sẽchỉdẫn quái vật
tới gần vịtrí của người chơi. Vịtrí chỉđịnh này sẽlấy từmột danh sách các điểm
quan trọng trên màn chơi hoặc trực tiếp lấy một điểm ngẫu nhiên gần người chơi
nếu họkhông ởgần bất cứđiểm quan trọng nào. Ngược lại, nếu chỉsốFear đạt
đủhoặc trên 100, Director sẽchỉthịquái rời đi một vịtrí khác trong màn chơi ở
xa nhân vật như phòng kếbên hoặc khu vực lân cận. Sựluân chuyển này đảm bảo
quái vật luôn là một sựmối nguy hiểm hiện hữu trong quá trình khám phá nhưng
người chơi đồng thời sẽcó các quãng nghỉnhất định đểkhông hoàn toàn bịđộng.
Điều này khiến cho trải nghiệm gameplay thửthách nhưng không khó chịu hay gò
bò.
Hình 6.1: Thông sốđiều chỉnh của AI Director
52

<!-- Page 63 -->
## Trang 63

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
VềFear, chỉsốnày liên tục giảm xuống khi ởtrên giá trị0, đảm bảo quái vật
luôn trong trạng thái săn đuổi người chơi. Giá trịbiến sẽđược tính toán trong mỗi
vòng lặp dựa trên các chỉsốgameplay gần nhất. Công thức tính toán của giá trị
được thểhiện dưới hình 6.2.
Hình 6.2: Công thức tính toán giá trịFear theo phiên
Trong đó :
• arggersiveFearPoint đánh giá hành vi của quái vật trong chu kỳhiện tại. Biến
này xác định xem người chơi bịtấn công nhiều không khi mỗi hành động của
quái được gắn một giá trịnguy hiểm khác nhau.
• timeSeeMonster thểhiện thời gian quái vật ởtrong tầm nhìn người chơi. Mỗi
giây quái ởtrong tầm nhìn camera sẽtăng thêm sốlượng điểm nhất định. Giá
trịnày sau đó được chia cho 3 đểđảm bảo cân bằng với các yếu tốkhác khi có
những người chơi chỉtập trung quan sát quái vật.
• DistanceVarProximity đánh giá giá trịkhoảng cách nhân vật đến người chơi.
Mỗi vùng khoảng cách cho vềmột giá trịkhác nhau với giá trịnhỏnhất là 0.
• IsMonsterCanReachPlayer chỉvềviệc vịtrí quái vật tới người chơi có phải
một đường thẳng không bịvật cản chặn lại không. Yếu tốnày được xét tới
trong trường hợp quái ởgần người chơi nhưng hai đối tượng ởhai phòng khác
nhau. Nếu người chơi ởkhoảng cách gần và quái vật có thểchạy thẳng tới
người chơi, fear sẽđược cộng thêm một lượng điểm lớn.
Với những người mới tiếp xúc, họcó thểmắc nhiều sai lầm dẫn đến thường
xuyên chạm mặt và bịtấn công. Lúc đó Fear sẽđẩy lên nhanh chóng đểgiảm tần
suất quái xuất hiện cho phép họcó nhiều thời gian nghỉhơn. Nói cách khác, việc
xem xét các yếu tốnày đểđảm bảo quái vật cân bằng với cảnhững người chơi thuần
thực dòng game và người chơi mới, đểtất cảđều có thểtận hưởng trò chơi.
Cuối cùng Director AI sẽkiểm soát hành vi quái vật trước các ảnh hưởng môi
trường và trạng thái người chơi. Ví dụ, nếu quái vật đang ởcác nguồn thức ăn và
quái vật có chức năng ngửi mùi, AI tổng sẽchỉthịnó bỏqua người chơi đểđến
vịtrí thức ăn. Hoặc người chơi ởtrong trạng thái ẩn nấp, quái vật sẽtạm thời bỏ
qua cơ chếngửi mùi đểhọcó cơ hội chạy thoát. Việc này cho phép các yếu tốmôi
trường ảnh hưởng đến hành vi của quái vật, khiến con quái có tính cách và hành
53

<!-- Page 64 -->
## Trang 64

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
động như một con thú săn mồi sống.
6.1.2
Hệthống Controller quái vật
Việc liên lạc giữa hệthống State Machine này và Director AI đảm nhiệm bởi
các controller. Trong đó, các hàm virtual thuộc lớp MonsterController gốc cho
phép các lớp dưới ghi đè phù hợp với quái vật đại diện. Việc thiết kếkếthừa các
lớp controller từmột lớp gốc đểphù hợp cho việc mởrộng và phát triển các con
quái vật mới cho game.
Các State còn chịu ảnh hưởng từcác biến ghi nhớtrong MonsterController. Các
biến này tăng lên hoặc giảm đi theo những lần tiếp xúc với người chơi và khi chạm
đến chỉsốnhất định, nó sẽmởkhóa thêm các tương tác mới cho hành vi của quái
vật.
Hình 6.3: Ví dụvềảnh hưởng của biến nhớsmell level tới hành vi quái vật Stalker
Hình 6.3 là ví dụbiến ghi nhớảnh hưởng tới hành vi ngửi mùi của Stalker. Khi
người chơi trong tầm quái vật đủlâu, Director AI sẽkích hoạt gọi tới StalkerCon-
troller đểnó chuyển sang trạng thái Tracking. Quái vật sẽquét môi trường xung
quanh tìm kiếm, tùy vào những thứnó tìm được đểhành động tương ứng. Đặc biệt,
Stalker có thểnhận biết người chơi trốn ởgần. Với mỗi lần nhận diện, biến smell
level sẽtăng lên và quái vật quay lại trạng thái idle. Khi smell level đạt đủgiới hạn,
quái vật mởkhóa hành vi mới ởlần quét tiếp theo, cho phép nó có thểđến phá tủ
đồvà đến kết liễu người chơi ngay lập tức. Điều này thúc đẩy người chơi không
54

<!-- Page 65 -->
## Trang 65

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
chỉứng biến thay đổi trong lối chơi mà phải quan sát và tìm kiếm đểhiểu được các
hành vi ẩn của quái vật.
6.2
Hệthống Game Event
Ngoài việc phát triển các hệthống cơ chếvà tính năng cho game, trò chơi yêu
cầu sựtương tác và liên lạc giữa các hệthống này khi gọi biến và lớp đối tượng. Tuy
nhiên điều đó có thểtạo ra nhiều ràng buộc lớn giữa các đối tượng, ảnh hưởng tới
cảquá trình phát triển và thửnghiệm. Một biện pháp được sửdụng rộng rãi theo
em tìm hiểu là hệthống sender-listener. Sender sẽsửdụng các scriptable object
làm tín hiện và chuyển tới listener kích hoạt các sựkiện trong game mà không cần
liên kết chặt chẽgiữa các đối tượng. Tuy nhiên, em nhận thấy bản thân hệthống
sender-listener cũng phát sinh các điểm yếu riêng trong quá trình sửdụng. Vì thế,
hệthống Game Event được thiết kếvào đểkhắc phục các điểm yếu này.
Vấn đềđầu tiên là các listener đôi khi không chỉcần nhận tín hiệu kích hoạt
UnityEvent, nó còn cần biết lớp đối tượng gửi là ai và nhận những thông tin nhấn
định từhọ. Ví dụtrong tựa trò chơi The Unseen, khi người chơi tương tác với
một tài liệu, đối tượng tài liệu đó sẽphải gửi đến UI cảthông tin và tên tài liệu
đểhiển thị. Vì thếởhệthống Game Event, em có sửdụng các scriptable object
GameEventwithData làm tín hiệu thay thế. Khác với GameEvent được dùng như
tín hiệu thường, GameEventWithData sẽyêu cầu truyền thêm hai biến sender và
data. Biến sender, khai báo dạng một Component, chỉđến lớp gửi thông tin cho
người nhận. Còn biến data, khai báo dạng một object, là thông tin được gửi kèm.
Bên nhận sẽlọc thông tin này và thực hiện sựkiện định sẵn với các biến được cho.
Vấn đềthứhai phát sinh khi dựán được mởrộng. Trong hệthống cũ, mỗi
lớp listener chỉnghe được một tín hiệu event duy nhất. Điều này sẽkhiến một
đối tượng bịđính một lượng lớn các lớp listener, đặc biệt là các đối tượng quan
trọng như UI hay các controller. Lớp GameEventMutiple được em thiết kếđểkhắc
phục yếu điểm trên. Thay vì chỉkhai báo một tín hiệu event duy nhất, listener của
GameEventMutiple khai báo một list GameEventPair, một cặp giá trịbao gồm một
scriptable object GameEventData và một UnityEvent tương ứng. Khi nhận một tín
hiệu bất kỳ, listener này sẽchạy duyệt qua tất cảgiá trịcác tín hiệu event trong list
trên. Nếu tìm thấy một tín hiệu trùng khớp, lớp sẽgọi tới UnityEvent tương ứng.
Việc này cho phép rút gọn tất cảcác lớp listener vềmột lớp duy nhất. Tuy không
thay đổi hiệu suất hoạt động, nó đảm bảo hiệu quảtrong kiểm soát và dễdàng
trong phát triển trò chơi. Hình 6.4 biểu diễn kết quảsau khi áp dụng thay đổi vào
hệthống ban đầu.
55

<!-- Page 66 -->
## Trang 66

CHƯƠNG 6. CÁC GIẢI PHÁP VÀ ĐÓNG GÓP NỔI BẬT
Hình 6.4: Áp dụng GameEventMutiple
56

<!-- Page 67 -->
## Trang 67

CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN
7.1
Kết luận
Qua quá trình thực hiện đồán, em đã có cơ hội vận dụng các kiến thức và kỹ
năng lập trình tiếp thu được vào thiết kếvà phát triển một trò chơi sinh tồn kinh dị
đáng sợvới cốt truyện bí ẩn. Các màn chơi cũng thiết kếtỉmỉvà thêm thắt các yếu
tốriêng biệt phù hợp bối cảnh và thửthách đặt ra. Cùng với đó, đồhọa được thiết
kếchân thực và chăm chút thêm các hiệu ứng môi trường và ánh sáng, cộng hưởng
thêm vào trải nghiệm thịgiác cho người chơi.
Một trong những đóng góp lớn nhất Đồán đã đạt được là hệthống hành vi kẻ
địch thông minh có thểáp dụng cho nhiều quái vật khác nhau. Hệthống không chỉ
tạo ra các thửthách khó nhằn với người chơi lâu năm của thểloại mà còn cân bằng
tạo điều kiện cho người mới tìm hiểu dễdàng nhanh chóng cuốn vào gameplay của
trò chơi. Hơn nữa, nó không bịràng buộc vào kích thước của trò chơi, đảm bảo khả
năng mởrộng trong quá trình phát triển sau này.
So với thịtrường hiện tại của dòng game sinh tồn kinh dị, "The Unseen" quả
thật vẫn còn nhiều điểm hạn chếnhất định như tối ưu hóa gameplay chưa ổn định,
các hoạt ảnh quái vật và cutscene sơ sài và hạn chếtrong việc nhận diện vật phẩm
có thểtương tác. Nhiều hình ảnh và thiết kếmodel chưa có sựđồng nhất vì thiếu
tài nguyên và kinh phí. Các thiết sót này yêu cầu sựcải thiện và đầu tư công sức
trong tương lai.
7.2
Hướng phát triển
Với những tính năng cơ bản và màn chơi được xây dựng, trò chơi sẽhướng tới
mức độhoàn thiện cao hơn. Trong tương lai, việc bổsung nốt các màn chơi và cốt
truyện chính sẽlà ưu tiên hàng đầu, đảm bảo người chơi được tận hưởng một tựa
game hoàn chỉnh. Bên cạnh đó, em cũng định hướng phát triển bổsung thêm tính
năng mới và cải tiến hệthống hiện tại, phục vụcho trải nghiệm người dùng.
Thứnhất, hình ảnh và âm thanh cũng môi trường sẽđược điều chỉnh tăng cường.
Một trong những vấn đềphải giải quyết là tối ưu hình ảnh, model và đểtránh giật
lag khi mởrộng quy mô các màn chơi tiếp theo. Em sẽtiếp tục tìm hiểu và áp dụng
các kĩ thuật đểtăng hiệu suất hoạt động của trò chơi, đảm bảo chất lượng cho sự
nhập tâm của người dùng mà không đánh đổi sựổn định trong gameplay.
Thứhai, các cơ chếmới hỗtrợkhám phá của người chơi thêm vào đểtăng trải
nghiệm của trò chơi hoàn thiện. Các vật phẩm đang được tương tác sẽđược đánh
dấu phát sáng cho phép người chơi dễnhận diện trong môi trường tối. Một bảng
57

<!-- Page 68 -->
## Trang 68

CHƯƠNG 7. KẾT LUẬN VÀ HƯỚNG PHÁT TRIỂN
ghi nhớcác nhiệm vụsẽđược thêm vào đểdễdàng theo dõi tiến trình game cũng
như diễn biến cốt truyện. Tùy vào kết quảcủa việc khảo sát người dùng, cơ chếkho
chứa đồ(Inventory) cũng sẽđược thiết kếkhông chỉsắp xếp các vật phẩm hiện tại
mà còn tạo điều kiện cho phát triển các vật phẩm và cơ chếmới.
Cuối cùng, các con quái vật mới sẽđược thêm vào dựa trên hệthống hiện tại,
hướng tới đa dạng sốlượng kẻđịch trong game. Những con quái vật mới sẽđược
thiết kếcẩn thận đểcân bằng với những kẻđịch trước và cơ chếcủa tựa game hoàn
chỉnh. Hệthống AI Director cũng có thểđược phát triển thêm đểphục vụcác mở
rộng này.
Bằng cách giải quyết những vấn đềnày, "The Unseen" sẽtiếp tục hoàn thiện và
phát triển, cung cấp cho người chơi game trải nghiệm tốt nhất. Những cải tiến theo
sẽnhắm tới không chỉgiữchân cộng đồng người chơi hiện tại mà còn thu hút người
chơi mới, tạo chỗđứng vững chắc cho "The Unseen" trên thịtrường game rộng lớn.
58

<!-- Page 69 -->
## Trang 69

TÀI LIỆU THAM KHẢO
[1] T. Fahs, Ign presents the history of survival horror, last update 2022-09-14.
[Online]. Available: https://www.ign.com/articles/2009/10/
30/ign-presents-the-history-of-survival-horror?_x_
tr_hist=true (visited on 05/08/2025).
[2] R. Barrels, Outlast, last update 2013-09-14. [Online]. Available: https://
redbarrelsgames.com/games/outlast/ (visited on 05/07/2025).
[3] F. Games, Amenesia, last update 2009. [Online]. Available: https : / /
amnesiagame.com/#main (visited on 05/07/2024).
[4] GameInformer, Discussing influences and mainstream horror with red bar-
rels, last update 2013-04-25. [Online]. Available: https://www.gameinformer.
com/games/outlast/b/pc/archive/2013/04/25/discussing-
mainstream-horror-and-influences-with-red-barrels.
aspx (visited on 05/06/2025).
[5] C. Assembly, Alien, last update 2024. [Online]. Available: https://www.
sega . com / alien - isolation / alien - isolation (visited on
05/06/2024).
[6] T. Thompson, Revisiting the ai of alien: Isolation, last update 2020-05-10.
[Online]. Available: https://www.gamedeveloper.com/design/
revisiting-the-ai-of-alien-isolation (visited on 05/05/2025).
[7] M. C. Marc Malmdorf Andersen Uffe Schjoedt, Playing with fear: A field
study in recreational horror, last update 2020-11-02. [Online]. Available:
https://journals.sagepub.com/doi/10.1177/0956797620972116
(visited on 05/08/2025).
[8] M. C. Coltan Scrivner John A Johnson, Pandemic practice: Horror fans and
morbidly curious individuals are more psychologically resilient during the
covid-19 pandemic, last update 2021-01-01. [Online]. Available: https:
//www.sciencedirect.com/science/article/pii/S019188692030588
via%3Dihub (visited on 05/08/2025).
[9] Unity, Ai navigation, last update 2025. [Online]. Available: https : / /
docs.unity3d.com/Packages/com.unity.ai.navigation@
2.0/manual/index.html (visited on 05/08/2025).
[10] Slayver, Survivalist character, last update 2025-06-06. [Online]. Available:
https://assetstore.unity.com/packages/3d/characters/
survivalist-character-181470 (visited on 02/13/2025).
59

<!-- Page 70 -->
## Trang 70

TÀI LIỆU THAM KHẢO
[11] A. Chykrii, Demon horror creature with weapon, last update 2025-06-06.
[Online]. Available: https://assetstore.unity.com/packages/
3d/characters/creatures/demon-horror-creature-with-
weapon-247792 (visited on 04/04/2023).
[12] A. Chykrii, Creep horror creature, last update 2023-02-24. [Online]. Avail-
able: https://assetstore.unity.com/packages/3d/characters/
creatures/creep-horror-creature-244853 (visited on 02/13/2025).
60