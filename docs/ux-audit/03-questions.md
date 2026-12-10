# Xác nhận nghiệp vụ và điểm duyệt tiếp theo

| Câu hỏi đã giải quyết | Phương án đã cân nhắc | Kết quả |
|---|---|---|
| Module nào bắt buộc giữ Main–Sub và theo định nghĩa nào? | Giữ pattern hiện hành toàn bộ, chỉ định theo module, hoặc giao quyền đề xuất | D01. Khang giao quyền đề xuất. Không cần hỏi lại theo từng module. |
| Nhân viên chỉ xem log của chính mình hay theo nghiệp vụ? | Phạm vi tài khoản hoặc phạm vi nghiệp vụ như BA | D02. Giữ theo nghiệp vụ. Bỏ giả định giới hạn actor_id cho mọi role nhân viên. |
| Tìm mã đơn ngoài 200 đơn mới nhất có thuộc nhu cầu không? | Tìm toàn bộ theo quyền hoặc giới hạn trong bộ nhớ | D03. Cần tìm toàn bộ theo quyền. |
| Hai owner cùng sửa commerce thì xử lý bản cũ thế nào? | Báo xung đột hoặc giữ cơ chế ghi đè sau cùng | D04. Báo xung đột, giữ nội dung nhập để so sánh. |

## Quyết định phê duyệt cho giai đoạn sau

| ID | Phạm vi và bằng chứng | Lựa chọn cụ thể | Đề xuất và tác động | Xác nhận |
|---|---|---|---|---|
| Q05 | 07, lỗi 2/20 dòng chọn khác lô | A. Pilot sửa nhận diện dòng theo thực thể; B. Chọn module khác làm pilot | A là thay đổi nhỏ, được kiểm bằng đối chiếu id trước khi gửi. Nếu hoãn, rủi ro nhầm lô còn trên form đề nghị | Chưa duyệt batch |
| Q06 | 02 và 22, mục tiêu đã duyệt tại D03/D04 | A. Duyệt thử dùng lại route đọc đơn hiện có và thiết kế kiểm version khi ghi ở hai batch riêng; B. Chỉ nghiệm thu prototype UI rồi duyệt hợp đồng sau | A cho phép chứng minh đúng scope tra cứu và chặn ghi đè nguyên tử. Chỉ cảnh báo ở UI chưa bảo đảm hai việc này | Chưa duyệt thay API |
| Q07 | 09, 12, 14, 16 thiếu dữ liệu hiển thị; 06 cần bản dịch theo locale | A. Rà endpoint được cấp hiện có trước, trình từng trường còn thiếu; B. Giữ các màn hiện tại đến khi định nghĩa xong nguồn dữ liệu | A tránh suy từ số liệu thiếu như số còn nhận/còn hoàn. Mỗi projection mới cần danh sách trường và role xét duyệt riêng | Chưa duyệt bổ sung trường |

Không còn câu hỏi về Main–Sub, scope log, phạm vi tìm đơn hoặc cách xử lý xung đột cho lượt audit này. Việc chưa phê duyệt triển khai là điểm dừng của giai đoạn, không làm phát sinh 23 trạng thái BLOCKED. [Biên bản quyết định](decisions.md) · [Roadmap](04-roadmap.md)

## Phỏng vấn Giai đoạn 3

**Kết quả ngày 01/12/2026.** Khang chọn toàn bộ phương án đề xuất. Trạng thái “chưa duyệt” trong bảng Q05–Q07 ở trên ghi thời điểm lập báo cáo. D06 chốt pilot 07 và hướng UX cho các lượt bên dưới. Các tình huống chưa được thử vẫn là ca kiểm tra, chưa có kết luận nghiệm thu. [Quyết định D06](decisions.md)

Người dẫn trình bày từng tình huống ngay trong cuộc trò chuyện. Khang có thể chọn đề xuất, chọn cách khác hoặc kể cách nhân viên đang làm. Mỗi câu trả lời chốt trải nghiệm của đúng module. Khi chuẩn bị triển khai, người dẫn trình lại phạm vi sửa, màn hình liên quan và tiêu chí nghiệm thu cho Khang duyệt riêng. Các ví dụ dưới đây minh họa thao tác. Số liệu đo được ghi rõ trong cột bằng chứng.

### Lượt 1 · Từ lô hàng đến phiếu điều chỉnh

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [07 · Kho & thiết bị](modules/07.md) | Trên WinForms, 2/20 dòng trả về mã lô khác mã của dòng được chọn. Lượt kiểm tra dừng trước khi gửi đề nghị. | Hai lô A và B cùng SKU. Khi nhân viên chọn B, họ cần thấy gì trước khi gửi? Có cần một lần xác nhận riêng? | Ghi rõ **Lô B · SKU** ngay cạnh số chênh và lý do trong form hiện có. Bấm Hủy về đúng B. So sánh với phương án có thêm một hộp xác nhận cho mỗi đề nghị. Nghiệm thu bằng cả hai lô sau sắp xếp và F5, mục tiêu 0/20 sai. |
| [10 · Kiểm kê / điều chỉnh](modules/10.md) | Nhân viên kho vào được danh sách phiếu ở 10. Thao tác lập đề nghị nằm ở 07. Trang 10 thiếu đường sang chọn lô. | Nhân viên phát hiện đếm lệch khi đang xem Kiểm kê. Họ sẽ bắt đầu tại đây hay thường vào Kho trước? | Thêm **Chọn lô để lập đề nghị** ở 10, dùng lại danh sách lô 07. Nếu cửa hàng chỉ bắt đầu ở Kho, một dòng chỉ dẫn ở 10 cũng đủ. Chủ cửa hàng vẫn duyệt tại 10. |

### Lượt 2 · Nhận một đơn nhập qua nhiều chuyến

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [09 · Nhập hàng](modules/09.md) | Chi tiết duyệt chỉ có đầu phiếu. Bộ chọn dòng khi nhận có số đặt, thiếu số đã nhận và số còn nhận. | Ví dụ đặt 5 máy, chuyến đầu nhận 2. Lần sau kho cần thấy con số nào ngay khi chọn dòng? Chủ cửa hàng cần xem dòng nào trước khi duyệt? | Hiện cả ba cột **Đặt 5 / Đã nhận 2 / Còn 3** ở bước nhận và danh sách hàng ở bước duyệt. Chốt nguồn dữ liệu thực và quyền từng trường trước khi đề xuất sửa API. |
| [08 · Nhà cung cấp](modules/08.md) | Chủ và kho mở được hồ sơ. Chưa thử nhà cung cấp ngừng hoạt động trong lúc còn phiếu nháp. | Tình huống nhà cung cấp ngừng giao khi phiếu còn nháp có thường gặp không? Nhân viên thực tế xử lý phiếu đó thế nào? | Dùng tình huống Khang mô tả làm ca kiểm thử màn nhập hàng và lịch sử. Tạm giữ giao diện hiện tại. |

### Lượt 3 · Đầu ca, tìm đơn và đối soát

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [01 · Tổng quan](modules/01.md) | Nhân viên xử lý đơn mở Tổng quan trên Windows thấy công việc kho rồi lỗi tải phiếu nhập. | Đầu ca, nhân viên xử lý đơn cần nhìn thấy hàng đợi nào trước? | Đưa nhóm đơn cần xử lý lên đầu, bấm một trạng thái để mở đúng danh sách đơn theo quyền. Khang chỉ định nhóm việc xuất hiện đầu tiên. |
| [02 · Đơn hàng](modules/02.md) | Source giới hạn ô tìm hiện tại trong 200 đơn tải sẵn. Clone có 134 đơn. Phạm vi tra toàn bộ theo quyền đã chốt ở D03. | Khi khách đọc mã qua điện thoại, nhân viên muốn dán mã vào ô đang dùng và nhấn Enter hay dùng lệnh tra riêng? | Dùng một ô tra mã, Enter để tìm toàn phạm vi được phép. Quay lại giữ danh sách đang làm. Xác minh bằng một đơn ngoài 200 dòng đầu. |
| [04 · Thanh toán mô phỏng](modules/04.md) | Cả 18/18 giao dịch đã kết thúc trong phép đo vẫn bật nút đối soát. Lượt kiểm tra chưa gửi lệnh. | Trên một giao dịch đã xong, nhân viên có cần biết vì sao nút ngừng hoạt động hay muốn ẩn hẳn nút? | Để nút ở vị trí quen thuộc, khóa và ghi lý do ngắn theo trạng thái. Người xử lý tránh phải mở rồi thoát form. |

### Lượt 4 · Từ số báo cáo đến chứng từ nguồn

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [17 · Thống kê hóa đơn](modules/17.md) | Thống kê của nhân viên lọc theo người phụ trách. Đường mở chứng từ theo kỳ từ biểu đồ thiếu điều kiện đó. | Ví dụ nhân viên thấy 3 hóa đơn trong kỳ rồi bấm vào con số. Họ cần thấy ba chứng từ nào và nhãn bộ lọc nào để đối chiếu? | Mang theo kỳ và người phụ trách từ thống kê, hiện cả hai ở danh sách nguồn. Kiểm bằng hai nhân viên có chứng từ cùng kỳ. |
| [03 · Hóa đơn](modules/03.md) | Đã mở danh sách và chi tiết. Chưa kiểm đủ xuất, lưu, mở lại PDF/XLSX và phục hồi lỗi mở tệp. | Khi đối chiếu, nhân viên ưu tiên xem PDF từng hóa đơn hay lấy bảng Excel theo bộ lọc? | Giữ form hiện tại và ưu tiên thử đầu ra dùng thường xuyên trước. Cả hai định dạng vẫn cần đối chiếu số liệu. |
| [18 · Báo cáo hoạt động](modules/18.md) | Bộ chọn ngày vẫn hiện ở báo cáo tồn, dù dữ liệu trả về là tồn hiện tại. | Khi xem tồn, kho có cần nhìn thấy thời điểm lấy số liệu? Có nghiệp vụ tra tồn lịch sử riêng cần ghi nhận không? | Hiện **Tồn tại thời điểm tải** cùng thời điểm đọc. Chỉ đưa bộ chọn ngày vào loại báo cáo thực sự dùng kỳ. Nhu cầu tồn lịch sử, nếu có, cần chốt phạm vi riêng. |

### Lượt 5 · Trả hàng, hoàn tiền và đối chiếu khách

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [13 · Trả hàng](modules/13.md) | Trong source, chỉ cần chọn dòng là một số nút sáng, cả khi hồ sơ đã qua bước tiếp nhận. Có hai đường hợp lệ đến kiểm định. | Kho cần nhìn thấy toàn bộ các bước để giải thích tiến độ hay chỉ thao tác làm được tiếp theo? | Nêu bước hiện tại, đặt thao tác hợp lệ cạnh hồ sơ và hiển thị các bước đã qua để tra cứu. Giữ cả hai đường kiểm định mà hệ thống cho phép. |
| [14 · Hoàn tiền](modules/14.md) | Khi phát hành phiếu ghi giảm, giao diện chỉ tải lại. Lệnh hoàn ở màn Hoàn tiền lại cần một dòng hoàn đã tồn tại. | Khi vừa có phiếu ghi giảm đầu tiên, chủ cửa hàng muốn mở bước hoàn ngay tại phiếu hay gom chứng từ đủ điều kiện rồi làm theo đợt? | Mở bước hoàn ngay từ phiếu, hiện khoản thực thu còn được hoàn theo dữ liệu máy chủ. Chủ vẫn xác nhận trước khi thực hiện. Nếu cửa hàng gom theo đợt, ưu tiên danh sách chứng từ chờ xử lý. |
| [11 · Khách hàng / điểm](modules/11.md) | Chủ và nhân viên mở được hồ sơ, mỗi loại lịch sử đọc tối đa 200 dòng. Chưa đối soát số dư qua một chuỗi trả/hoàn. | Khi khách thắc mắc về số dư sau hoàn hoặc thu cũ, nhân viên bắt đầu đối chiếu từ số đơn hay từ giao dịch gần nhất? | Giữ các tab hiện tại. Dùng cách tra thực tế để kiểm số dư, chứng từ nguồn và đường quay về đúng khách. |

### Lượt 6 · Hồ sơ thu cũ và bảo hành

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [15 · Thu cũ & số dư](modules/15.md) | Form kiểm định gửi danh sách ảnh rỗng, còn dịch vụ yêu cầu ảnh với hồ sơ từ xa. Phát hiện từ source. | Khi kiện từ xa đến kho, nhân viên thuận tay gắn ảnh lúc mở kiện hay trong lúc điền kết quả kiểm định? | Ngay trong hồ sơ kiểm định, cho gắn ảnh riêng trước khi gửi, nhìn lại ảnh đã chọn và bổ sung khi cần. Xác minh đường lưu ảnh theo đúng quyền. |
| [16 · BotZone Care](modules/16.md) | UI dựa vào trạng thái đổi máy, service còn kiểm sự kiện chủ đã duyệt. Clone chưa có hồ sơ để đo tình huống này. | Với hai máy cùng SKU, kho thường nhận đúng hồ sơ bằng mã yêu cầu, serial hay cả hai? | Hiện mã hồ sơ và serial khi có dữ liệu. Phân biệt **Chờ chủ duyệt** với **Kho có thể xuất** bằng quyết định đã lưu. Cần hồ sơ test cho cả hai trạng thái. |

### Lượt 7 · Danh mục, bản dịch và ưu đãi

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [06 · Sản phẩm & phiên bản](modules/06.md) | Mở sửa một dòng đã có tên trên Windows, ba ô tên, mô tả, tiêu đề SEO đều trống. Chưa gửi lệnh lưu. | Nếu chỉ sửa SEO tiếng Anh, nhân viên mong thấy bản nào khi mở? Nếu sản phẩm chưa có tiếng Anh thì họ muốn bắt đầu ra sao? | Tải bản đang được phép sửa theo đúng ngôn ngữ. Phân biệt rõ **chưa có bản dịch** với **tải lỗi** để nhân viên biết khi nào có thể nhập mới. |
| [05 · Nhóm sản phẩm](modules/05.md) | Đã thấy mã, tên và trạng thái. Chưa thử ngừng một nhóm mà sản phẩm hiện tại đang dùng. | Khi một nhóm ngừng dùng, người quản lý đang kiểm tra sản phẩm cũ cần nhận ra nhóm đó như thế nào? | Giữ bố cục. Dùng một sản phẩm cũ và một mẫu mới để kiểm nhãn, bộ chọn và quy tắc hiện hành, rồi trình lại nếu phát hiện lệch nghiệp vụ. |
| [12 · Ưu đãi](modules/12.md) | Chi tiết hiện mã và giới hạn lượt, thiếu mức giảm và thời hạn của phiên bản áp dụng. | Khi khách hỏi “mã này dùng hôm nay được không?”, nhân viên cần đọc thông tin gì đầu tiên? | Hiện mức giảm, thời gian hiệu lực và điều kiện áp dụng cùng nhau, tách tình trạng bật mã khỏi hiệu lực theo ngày. Rà nguồn và quyền đọc trước khi trình bổ sung trường. |

### Lượt 8 · Từ tài nguyên đến nội dung công khai

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [19 · Nội dung trang chủ](modules/19.md) | Chủ và nhân viên nội dung đã mở được màn hình. Chưa thử xuất bản, khôi phục và xung đột giữa hai phiên. | Khi cần kiểm một thay đổi trước khi công khai, người biên tập thực tế đối chiếu bản nháp với điểm nào trên trang? | Giữ các tab và dùng một khối nội dung do Khang nêu để kiểm nháp, xem trước, xuất bản và khôi phục trên dữ liệu test. |
| [20 · Ảnh & tài nguyên](modules/20.md) | Source của bảng và cửa sổ chi tiết chỉ cung cấp thuộc tính tệp. Clone trống nên chưa đo chọn giữa hai ảnh giống thông số. | Khi tìm ảnh để gắn lên trang chủ, nhân viên nhận ra ảnh bằng hình, tên tệp hay cả hai? | Xem ảnh ngay khi chọn dòng, kèm định danh dễ tra nếu nguồn có. Tệp mô hình 3D có nhãn riêng. Kiểm bằng hai ảnh cùng định dạng và kích thước. |

### Lượt 9 · Quản trị cửa hàng và truy vết

| Module | Bằng chứng | Câu hỏi cho Khang | Đề xuất và tác động |
|---|---|---|---|
| [21 · Nhân viên / quyền](modules/21.md) | Lưu thay đổi nhân viên sẽ thu hồi các phiên hiện có. Form hiện tại có lý do nhưng thiếu thông báo tác động. | Khi sắp lưu, chủ cần thấy cảnh báo ngay trên form hay thêm hộp xác nhận riêng? | Hiện tên nhân viên và việc tất cả phiên của họ sẽ kết thúc ngay cạnh nút Lưu. Không thêm lượt bấm nếu phần thông báo đã đủ rõ. |
| [22 · Cài đặt cửa hàng](modules/22.md) | Source cho thấy một lần lưu có thể gửi lại cả nhóm chính sách đã cũ. D04 đã chốt báo xung đột và giữ nội dung nhập. | Khi hai chủ cùng sửa, Khang muốn đối chiếu chỉ các trường khác nhau trước hay xem toàn bộ nhóm? | Ưu tiên các dòng khác nhau, đặt giá trị đã lưu cạnh giá trị đang nhập. Trình riêng điều kiện kiểm phiên bản phía máy chủ trước khi sửa. |
| [23 · Nhật ký](modules/23.md) | Truy vấn sắp theo mã sự kiện trước khi phân trang. Mã UUID không thể hiện trình tự thao tác. Phạm vi theo nghiệp vụ đã chốt ở D02. | Khi tìm “ai vừa làm việc này”, nhân viên hay bắt đầu bằng sự kiện mới nhất hay bằng mã hồ sơ? | Mặc định mới nhất trước, cho tra theo hồ sơ trong phạm vi đã có. Kiểm cả hai sự kiện cùng thời điểm và ranh giới giữa các trang. |

Ghi các phương án Khang chọn và các chỉnh sửa của Khang vào [biên bản quyết định](decisions.md). Các module đang mang nhãn UNVERIFIED dùng câu trả lời để chọn tình huống thử sát thực tế. Năm module này tiếp tục giữ giao diện hiện tại trong kế hoạch.
