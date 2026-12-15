#!/usr/bin/env python3
"""Generate the sales history of a small Apple reseller, from its opening on 1/1/2023 to yesterday.

The output is one SQL transaction that writes the same rows the shop's own commands write: customers, orders with
their lines and unit amounts, stock bought in monthly purchase orders, invoices issued at handoff, payments, shipments,
BotZone Care, vouchers from seasonal campaigns, returns with credit notes and refunds, reward points and the audit trail.
Every value is derived from a fixed random seed, so the same command yields the same history. Nothing existing is
changed or deleted; rows are keyed by deterministic ids and a marker in app_settings refuses a second run.

    python scripts/seed-history.py --db botzone_history_trial --out .tmp/history.sql
    docker exec -i botzone-db-1 psql -U postgres -d <db> -v ON_ERROR_STOP=1 -q -f - < .tmp/history.sql
"""
import argparse, datetime as dt, json, math, random, subprocess, unicodedata, uuid

NS = uuid.UUID('6f1d6c8e-2d8a-4b52-9a51-1c0de0b07a11')
VN = dt.timezone(dt.timedelta(hours=7))
OPENING = dt.datetime(2023, 1, 1, tzinfo=VN)
MARKER = 'seed:history:v1'


class Raw(str):
    """A SQL expression written as is, for ids the database already holds."""


def U(*key):
    return str(uuid.uuid5(NS, ':'.join(map(str, key))))


def psql(db, sql):
    out = subprocess.run(['docker', 'exec', '-i', 'botzone-db-1', 'psql', '-U', 'postgres', '-d', db, '-At', '-c', sql],
                         capture_output=True, check=True)
    return out.stdout.decode('utf-8').strip()


# ---------------------------------------------------------------- catalogue knowledge
# When each model reached the shop (Vietnam availability), and how buyers spread over it.
LAUNCH = {
    'P13': '2021-10-01', 'P14': '2022-10-14', 'P15': '2023-09-29', 'P16': '2024-09-27', 'P17': '2025-09-26',
    'P18PRO': '2026-09-25', 'P18MAX': '2026-09-25', 'DUO': '2026-11-06',
    'AP2': '2022-10-01', 'AP3': '2025-09-26', 'APMAX2': '2026-05-15',
    'AIRTAG1': '2021-05-01', 'AIRTAG2': '2026-05-15', 'CABLE60': '2022-01-01', 'POWER20': '2021-01-01',
    'PENCILC': '2023-11-10', 'PENCILPRO': '2024-05-24', 'KEYBOARDC': '2024-11-08', 'MOUSEC': '2024-11-08',
    'CASE18MAX': '2026-09-25',
    'WATCH11': '2025-09-26', 'WATCH12': '2026-09-25',
    'IPA3': '2025-03-14', 'IPA4': '2026-03-13', 'IPP5': '2025-10-24',
    'MBA4': '2025-03-14', 'MBA5': '2026-03-13', 'MINI6': '2026-06-12',
    'TV3': '2022-11-04', 'TVA19': '2026-10-16', 'HOMEPOD2': '2023-02-03',
    'STUDIO22': '2022-03-18', 'STUDIO26': '2026-03-13',
    'VISION2': '2024-07-12', 'VISION5': '2025-10-24',
}
# Phones a year (500 on average, some years better than others) and orders without a phone.
PHONES = {2023: 430, 2024: 560, 2025: 470, 2026: 535}
OTHERS = {2023: 300, 2024: 380, 2025: 470, 2026: 560}
CATEGORY_SHARE = {'airpods': .30, 'accessories': .36, 'watch': .12, 'ipad': .11, 'mac': .07, 'tv-home': .03, 'displays': .008, 'vision': .004}
COST_RATIO = {'iphone': .90, 'ipad': .89, 'mac': .89, 'watch': .87, 'airpods': .80, 'accessories': .62, 'tv-home': .86, 'displays': .88, 'vision': .90}
PRICE_DRIFT = {'iphone': .16, 'ipad': .12, 'mac': .12, 'watch': .12, 'airpods': .06, 'accessories': 0, 'tv-home': .06, 'displays': .06, 'vision': .08}
TET = {2023: '2023-01-22', 2024: '2024-02-10', 2025: '2025-01-29', 2026: '2026-02-17'}
MONTH = {1: 1.22, 2: .92, 3: .86, 4: .80, 5: .86, 6: .80, 7: .78, 8: .95, 9: 1.02, 10: 1.32, 11: 1.30, 12: 1.24}
WEEKDAY = [.90, .86, .90, .96, 1.06, 1.24, 1.18]

SURNAMES = ['Nguyễn'] * 8 + ['Trần'] * 3 + ['Lê'] * 3 + ['Phạm'] * 2 + ['Hoàng', 'Huỳnh', 'Phan', 'Vũ', 'Võ', 'Đặng', 'Bùi', 'Đỗ', 'Hồ', 'Ngô', 'Dương', 'Lý', 'Trương', 'Đinh', 'Lâm', 'Mai', 'Tô', 'Châu']
MALE_MID = ['Văn', 'Minh', 'Đức', 'Quốc', 'Hoàng', 'Thanh', 'Gia', 'Hữu', 'Công', 'Tuấn', 'Nhật', 'Anh']
FEMALE_MID = ['Thị', 'Ngọc', 'Thu', 'Thanh', 'Bảo', 'Khánh', 'Mỹ', 'Phương', 'Hoài', 'Kim', 'Diệu']
MALE = ['Huy', 'Khang', 'Phúc', 'Tuấn', 'Hùng', 'Long', 'Nam', 'Quân', 'Bảo', 'Đạt', 'Khoa', 'Minh', 'Trí', 'Thịnh', 'Vinh', 'Sơn', 'Tài', 'Hiếu', 'Lộc', 'Duy', 'Phong', 'Toàn', 'Kiên', 'Nhân', 'Tùng', 'Thắng', 'Hưng', 'Quang', 'An', 'Tín']
FEMALE = ['Anh', 'Linh', 'Trang', 'Hương', 'Ngân', 'Vy', 'Thảo', 'Hà', 'Mai', 'Nhi', 'Trâm', 'Quyên', 'Hân', 'Yến', 'Duyên', 'Phương', 'Uyên', 'Châu', 'Giang', 'Tiên', 'My', 'Ngọc', 'Hằng', 'Lan', 'Thư', 'Như', 'Oanh', 'Tâm']
PLACES = [  # province, share, wards, streets, days to deliver
    ('Hồ Chí Minh', .58, ['Phường Sài Gòn', 'Phường Bến Thành', 'Phường Tân Định', 'Phường Bàn Cờ', 'Phường Xuân Hòa', 'Phường Gia Định', 'Phường Bình Thạnh', 'Phường Phú Nhuận', 'Phường Tân Sơn Hòa', 'Phường Gò Vấp', 'Phường Hạnh Thông', 'Phường Thủ Đức', 'Phường Hiệp Bình', 'Phường Tân Bình', 'Phường Bảy Hiền', 'Phường Chợ Lớn', 'Phường An Đông', 'Phường Bình Tây', 'Phường Tân Hưng', 'Phường Phú Thuận', 'Phường An Khánh', 'Phường Thủ Dầu Một', 'Phường Dĩ An', 'Phường Thuận An'],
     ['Nguyễn Huệ', 'Lê Lợi', 'Hai Bà Trưng', 'Pasteur', 'Nam Kỳ Khởi Nghĩa', 'Điện Biên Phủ', 'Cách Mạng Tháng Tám', 'Võ Văn Tần', 'Nguyễn Đình Chiểu', 'Phan Xích Long', 'Lê Văn Sỹ', 'Hoàng Văn Thụ', 'Nguyễn Văn Trỗi', 'Quang Trung', 'Phan Văn Trị', 'Xô Viết Nghệ Tĩnh', 'Đinh Tiên Hoàng', 'Nguyễn Thị Minh Khai', 'Trần Hưng Đạo', 'Võ Văn Ngân', 'Kha Vạn Cân', 'Nguyễn Thị Thập', 'Huỳnh Tấn Phát', 'Lý Thường Kiệt', 'Cộng Hòa', 'Âu Cơ', 'Lũy Bán Bích'], (0.5, 1.6)),
    ('Hà Nội', .10, ['Phường Hoàn Kiếm', 'Phường Ba Đình', 'Phường Cầu Giấy', 'Phường Đống Đa', 'Phường Hai Bà Trưng', 'Phường Tây Hồ', 'Phường Thanh Xuân', 'Phường Long Biên'],
     ['Tràng Tiền', 'Hàng Bài', 'Kim Mã', 'Xuân Thủy', 'Cầu Giấy', 'Láng Hạ', 'Tây Sơn', 'Bạch Mai', 'Lạc Long Quân', 'Nguyễn Trãi', 'Nguyễn Văn Cừ'], (2, 3.5)),
    ('Đồng Nai', .07, ['Phường Biên Hòa', 'Phường Trấn Biên', 'Phường Tam Hiệp', 'Phường Long Bình', 'Phường Long Khánh'],
     ['Phạm Văn Thuận', 'Đồng Khởi', 'Võ Thị Sáu', 'Nguyễn Ái Quốc', 'Hà Huy Giáp'], (1, 2)),
    ('Tây Ninh', .04, ['Phường Long An', 'Phường Tân An', 'Phường Tây Ninh', 'Xã Đức Hòa'], ['Hùng Vương', 'Nguyễn Trung Trực', 'Trưng Nữ Vương'], (1, 2.5)),
    ('Đà Nẵng', .05, ['Phường Hải Châu', 'Phường Thanh Khê', 'Phường Sơn Trà', 'Phường Ngũ Hành Sơn', 'Phường Hội An'],
     ['Bạch Đằng', 'Nguyễn Văn Linh', 'Lê Duẩn', 'Hùng Vương', 'Võ Nguyên Giáp'], (2, 3)),
    ('Cần Thơ', .05, ['Phường Ninh Kiều', 'Phường Cái Khế', 'Phường An Bình', 'Phường Sóc Trăng'], ['Ba Tháng Hai', 'Nguyễn Văn Cừ', 'Trần Hưng Đạo', 'Hòa Bình'], (2, 3)),
    ('Vĩnh Long', .03, ['Phường Long Châu', 'Phường Bến Tre', 'Phường Trà Vinh'], ['Phạm Thái Bường', 'Đồng Khởi', 'Nguyễn Đáng'], (2, 3)),
    ('Khánh Hòa', .03, ['Phường Nha Trang', 'Phường Bắc Nha Trang', 'Phường Phan Rang'], ['Trần Phú', 'Thái Nguyên', 'Lê Thánh Tôn'], (2, 3.5)),
    ('Lâm Đồng', .02, ['Phường Xuân Hương - Đà Lạt', 'Phường Lâm Viên - Đà Lạt', 'Phường Phan Thiết'], ['Phan Đình Phùng', 'Ba Tháng Hai', 'Trần Phú'], (2, 3.5)),
    ('Đồng Tháp', .015, ['Phường Cao Lãnh', 'Phường Mỹ Tho'], ['Lý Thường Kiệt', 'Ấp Bắc'], (2, 3)),
    ('An Giang', .015, ['Phường Long Xuyên', 'Phường Rạch Giá'], ['Trần Hưng Đạo', 'Nguyễn Trung Trực'], (2, 3.5)),
    ('Hải Phòng', .015, ['Phường Hồng Bàng', 'Phường Ngô Quyền', 'Phường Lê Chân'], ['Lạch Tray', 'Điện Biên Phủ', 'Tô Hiệu'], (2.5, 4)),
    ('Thừa Thiên Huế', .01, ['Phường Thuận Hóa', 'Phường Phú Xuân'], ['Lê Lợi', 'Hùng Vương'], (2.5, 4)),
]
CAMPAIGNS = [  # code, name, type, value, max discount, min purchase, start, end, scope
    ('TET2023', 'Lì xì Tết Quý Mão', 'percentage', 5, 800_000, 3_000_000, '2023-01-05', '2023-01-21', None),
    ('TUUTRUONG23', 'Mùa tựu trường 2023', 'fixed', 300_000, 300_000, 5_000_000, '2023-08-01', '2023-08-31', None),
    ('LENDOI15', 'Lên đời iPhone 15', 'fixed', 1_000_000, 1_000_000, 0, '2023-09-29', '2023-10-31', ['P15']),
    ('BLACKFRIDAY23', 'Black Friday 2023', 'percentage', 7, 1_500_000, 2_000_000, '2023-11-20', '2023-11-27', None),
    ('NOEL2023', 'Giáng sinh an lành 2023', 'fixed', 200_000, 200_000, 2_000_000, '2023-12-15', '2023-12-25', None),
    ('TET2024', 'Lì xì Tết Giáp Thìn', 'percentage', 5, 1_000_000, 3_000_000, '2024-01-20', '2024-02-08', None),
    ('LENDOI16', 'Lên đời iPhone 16', 'fixed', 1_200_000, 1_200_000, 0, '2024-09-27', '2024-10-31', ['P16']),
    ('SALE1111-24', 'Ngày độc thân 11.11 · Phụ kiện', 'percentage', 10, 500_000, 1_000_000, '2024-11-11', '2024-11-12', ['@airpods', '@accessories']),
    ('BLACKFRIDAY24', 'Black Friday 2024', 'percentage', 7, 1_500_000, 2_000_000, '2024-11-25', '2024-12-02', None),
    ('TET2025', 'Lì xì Tết Ất Tỵ', 'percentage', 5, 1_000_000, 3_000_000, '2025-01-08', '2025-01-27', None),
    ('TUUTRUONG25', 'Tựu trường 2025 · iPad & Mac', 'fixed', 500_000, 500_000, 10_000_000, '2025-07-15', '2025-08-31', ['@ipad', '@mac']),
    ('LENDOI17', 'Lên đời iPhone 17', 'fixed', 1_500_000, 1_500_000, 0, '2025-09-26', '2025-10-31', ['P17']),
    ('SALE1111-25', 'Ngày độc thân 11.11 · Phụ kiện', 'percentage', 10, 500_000, 1_000_000, '2025-11-11', '2025-11-12', ['@airpods', '@accessories']),
    ('BLACKFRIDAY25', 'Black Friday 2025', 'percentage', 8, 2_000_000, 2_000_000, '2025-11-24', '2025-12-01', None),
    ('TET2026', 'Lì xì Tết Bính Ngọ', 'percentage', 5, 1_200_000, 3_000_000, '2026-01-25', '2026-02-15', None),
    ('TUUTRUONG26', 'Tựu trường 2026 · iPad & Mac', 'fixed', 500_000, 500_000, 10_000_000, '2026-07-15', '2026-08-31', ['@ipad', '@mac']),
    ('LENDOI18', 'Lên đời iPhone 18 Pro', 'fixed', 2_000_000, 2_000_000, 0, '2026-09-25', '2026-10-31', ['P18PRO', 'P18MAX']),
    ('SALE1111-26', 'Ngày độc thân 11.11 · Phụ kiện', 'percentage', 10, 500_000, 1_000_000, '2026-11-11', '2026-11-12', ['@airpods', '@accessories']),
    ('BLACKFRIDAY26', 'Black Friday 2026', 'percentage', 8, 2_000_000, 2_000_000, '2026-11-23', '2026-11-30', None),
]
SUPPLIERS = [  # id key, code, name, contact, categories
    ('devices', 'NCC-MINHPHAT', 'Công ty TNHH Phân phối Thiết bị số Minh Phát', 'kinhdoanh@minhphat.botzone.local · 028 3930 1188', {'iphone', 'ipad', 'mac', 'watch', 'vision'}),
    ('audio', 'NCC-ANKHANG', 'Công ty CP Phụ kiện Công nghệ An Khang', 'banhang@ankhang.botzone.local · 028 3822 6060', {'airpods', 'accessories'}),
    ('home', 'NCC-SAOVIET', 'Công ty TNHH Thương mại Sao Việt', 'order@saoviet.botzone.local · 028 3511 2468', {'tv-home', 'displays'}),
]
STAFF = [('demo-nv01', 'Nhân viên 01', 'NV01', '2023-01-01', None, 1.0), ('demo-nv03', 'Nhân viên 03', 'NV03', '2023-03-15', '2025-06-30', .8),
         ('demo-nv02', 'Nhân viên 02', 'NV02', '2023-07-01', None, .95)]
# What the storefront says about each model, instead of the coursework placeholder text.
DESCRIPTIONS = {
    'P13': ('iPhone 13 với chip A15 Bionic, màn hình Super Retina XDR 6,1 inch và camera kép 12MP chụp đêm tốt. Lựa chọn bền bỉ, giá dễ tiếp cận cho người lần đầu dùng iPhone.',
            'iPhone 13 with the A15 Bionic chip, a 6.1-inch Super Retina XDR display and a dual 12MP camera that handles low light well. A durable, affordable first iPhone.'),
    'P14': ('iPhone 14 có chip A15 Bionic 5 nhân GPU, camera chính 12MP cảm biến lớn hơn, Phát hiện va chạm và SOS khẩn cấp. Pin dùng trọn ngày.',
            'iPhone 14 with a 5-core GPU A15 Bionic, a larger 12MP main sensor, Crash Detection and Emergency SOS. All-day battery life.'),
    'P15': ('iPhone 15 có Dynamic Island, camera chính 48MP, cổng USB-C và khung nhôm bo cong. Màu pha lê nhẹ, cầm êm tay.',
            'iPhone 15 brings Dynamic Island, a 48MP main camera, USB-C and a contoured aluminium frame in soft colour-infused glass.'),
    'P16': ('iPhone 16 với chip A18, nút Điều khiển Camera, hỗ trợ Apple Intelligence và camera kép xếp dọc quay video không gian.',
            'iPhone 16 with the A18 chip, Camera Control, Apple Intelligence and a vertical dual camera for spatial video.'),
    'P17': ('iPhone 17 có màn hình ProMotion 120Hz, chip A19, camera trước Center Stage 18MP và dung lượng khởi điểm 256GB.',
            'iPhone 17 with a 120Hz ProMotion display, the A19 chip, an 18MP Center Stage front camera and 256GB to start.'),
    'P18PRO': ('iPhone 18 Pro với chip A20 Pro, cụm ba camera 48MP, khung nhôm tản nhiệt buồng hơi và thời lượng pin dài nhất trên dòng Pro cỡ nhỏ.',
               'iPhone 18 Pro with the A20 Pro chip, a triple 48MP camera system, a vapour-chamber aluminium unibody and the longest battery life of any compact Pro.'),
    'P18MAX': ('iPhone 18 Pro Max màn hình 6,9 inch, zoom quang 8x, quay video ProRes RAW và pin dùng hai ngày cho người dùng phổ thông.',
               'iPhone 18 Pro Max with a 6.9-inch display, 8x optical zoom, ProRes RAW video and up to two days of typical use.'),
    'DUO': ('iPhone Duo gập mở thành màn hình 7,8 inch, gập lại vừa túi áo. Bản lề titan, nếp gấp gần như vô hình và chip A20 Pro.',
            'iPhone Duo unfolds into a 7.8-inch display and folds to fit a shirt pocket, with a titanium hinge, a near-invisible crease and the A20 Pro chip.'),
    'AP2': ('AirPods Pro thế hệ 2 chống ồn chủ động gấp đôi, chế độ Xuyên âm thích ứng và hộp sạc USB-C có loa tìm kiếm.',
            'AirPods Pro (2nd generation) with up to twice the Active Noise Cancellation, Adaptive Transparency and a USB-C case with a speaker for Find My.'),
    'AP3': ('AirPods Pro 3 chống ồn mạnh nhất từ trước đến nay, cảm biến nhịp tim khi tập luyện và nút tai vừa vặn hơn.',
            'AirPods Pro 3 with the strongest noise cancellation yet, heart-rate sensing during workouts and a better fit.'),
    'APMAX2': ('AirPods Max 2 trùm tai, âm thanh Lossless qua USB-C, chống ồn chủ động và âm thanh không gian cá nhân hóa.',
               'AirPods Max 2 over-ear headphones with lossless audio over USB-C, Active Noise Cancellation and personalised Spatial Audio.'),
    'AIRTAG1': ('AirTag gắn chìa khóa, ví hay balo để tìm bằng ứng dụng Tìm, pin dùng khoảng một năm.',
                'Attach AirTag to keys, a wallet or a bag and find them in the Find My app. The battery lasts about a year.'),
    'AIRTAG2': ('AirTag thế hệ 2 tìm chính xác xa hơn, loa to hơn và tìm được qua Apple Watch.',
                'AirTag (2nd generation) with longer-range Precision Finding, a louder speaker and finding from Apple Watch.'),
    'CABLE60': ('Cáp sạc USB-C 60W dài 1 m, dây bện bền, dùng cho iPhone, iPad và MacBook Air.', 'A 1 m woven 60W USB-C charge cable for iPhone, iPad and MacBook Air.'),
    'POWER20': ('Củ sạc nhanh USB-C 20W chính hãng, sạc iPhone đến 50% trong khoảng 30 phút.', 'The genuine 20W USB-C power adapter charges iPhone to 50% in around 30 minutes.'),
    'PENCILC': ('Apple Pencil USB-C để ghi chú, vẽ phác và đánh dấu tài liệu trên iPad, ghép từ tính và sạc qua cáp.', 'Apple Pencil (USB-C) for notes, sketches and markup on iPad. Attaches magnetically and charges over a cable.'),
    'PENCILPRO': ('Apple Pencil Pro có cảm biến bóp, xoay con quay hồi chuyển và rung phản hồi, dành cho iPad Pro và iPad Air.', 'Apple Pencil Pro with squeeze, barrel roll and haptic feedback for iPad Pro and iPad Air.'),
    'KEYBOARDC': ('Magic Keyboard sạc USB-C, gõ êm, kết nối Bluetooth tự động với Mac.', 'Magic Keyboard with USB-C charging, a quiet comfortable action and automatic pairing with Mac.'),
    'MOUSEC': ('Magic Mouse bề mặt Multi-Touch, sạc USB-C, cuộn và vuốt mượt trên Mac.', 'Magic Mouse with a Multi-Touch surface and USB-C charging for smooth scrolling and gestures on Mac.'),
    'CASE18MAX': ('Ốp silicon MagSafe cho iPhone 18 Pro Max, mặt trong lót sợi mịn, gắn sạc MagSafe chính xác.', 'Silicone Case with MagSafe for iPhone 18 Pro Max, soft microfibre lining and precise MagSafe alignment.'),
    'WATCH11': ('Apple Watch Series 11 theo dõi giấc ngủ, cảnh báo tăng huyết áp, pin 24 giờ và kính chống trầy cứng gấp đôi.', 'Apple Watch Series 11 with sleep scoring, hypertension notifications, 24-hour battery and twice as scratch-resistant glass.'),
    'WATCH12': ('Apple Watch Series 12 màn hình sáng hơn, chip S11 và các chỉ số sức khỏe mới cho người tập luyện.', 'Apple Watch Series 12 with a brighter display, the S11 chip and new health metrics for training.'),
    'IPA3': ('iPad Air 11 inch chip M3, hỗ trợ Apple Pencil Pro và Magic Keyboard, mỏng nhẹ cho học tập và làm việc.', 'iPad Air 11-inch with M3, support for Apple Pencil Pro and Magic Keyboard, light enough for study and work.'),
    'IPA4': ('iPad Air 11 inch chip M4, hiệu năng đồ họa cao hơn và Wi-Fi 7.', 'iPad Air 11-inch with M4, faster graphics and Wi-Fi 7.'),
    'IPP5': ('iPad Pro 11 inch chip M5, màn hình Ultra Retina XDR OLED kép và thiết kế mỏng 5,3 mm.', 'iPad Pro 11-inch with M5, a tandem OLED Ultra Retina XDR display and a 5.3 mm design.'),
    'MBA4': ('MacBook Air 13 inch chip M4, không quạt, pin đến 18 giờ, xuất hai màn hình ngoài.', 'MacBook Air 13-inch with M4: fanless, up to 18 hours of battery and two external displays.'),
    'MBA5': ('MacBook Air 13 inch chip M5, Neural Engine nhanh hơn cho Apple Intelligence và pin cả ngày.', 'MacBook Air 13-inch with M5, a faster Neural Engine for Apple Intelligence and all-day battery.'),
    'MINI6': ('Mac mini chip M6 nhỏ gọn, cổng Thunderbolt mặt trước, đủ mạnh cho văn phòng và dựng phim.', 'Mac mini with M6 in a tiny footprint, front Thunderbolt ports and power for office work and video editing.'),
    'TV3': ('Apple TV 4K thế hệ 3 phát Dolby Vision, HDR10+ và Dolby Atmos, điều khiển Siri Remote USB-C.', 'Apple TV 4K (3rd generation) with Dolby Vision, HDR10+, Dolby Atmos and a USB-C Siri Remote.'),
    'TVA19': ('Apple TV 4K chip A19, phản hồi nhanh hơn và làm trung tâm nhà thông minh.', 'Apple TV 4K with A19, faster responses and a smart-home hub built in.'),
    'HOMEPOD2': ('HomePod thế hệ 2 âm thanh không gian, cảm biến nhiệt độ và độ ẩm, điều khiển nhà thông minh.', 'HomePod (2nd generation) with Spatial Audio, temperature and humidity sensing and smart-home control.'),
    'STUDIO22': ('Studio Display 27 inch 5K Retina, camera 12MP Center Stage và sáu loa.', 'Studio Display: a 27-inch 5K Retina display with a 12MP Center Stage camera and six speakers.'),
    'STUDIO26': ('Studio Display 2026 tần số quét 120Hz, độ sáng cao hơn và cổng Thunderbolt 5.', 'Studio Display (2026) with 120Hz refresh, higher brightness and Thunderbolt 5.'),
    'VISION2': ('Apple Vision Pro chip M2, máy tính không gian với màn hình micro-OLED và điều khiển bằng mắt, tay, giọng nói.', 'Apple Vision Pro with M2: a spatial computer with micro-OLED displays, controlled by eyes, hands and voice.'),
    'VISION5': ('Apple Vision Pro chip M5, hiển thị sắc nét hơn, pin lâu hơn và dây đeo Dual Knit thoải mái.', 'Apple Vision Pro with M5: sharper rendering, longer battery and the comfortable Dual Knit Band.'),
}
STAFF_JOINED = {'demo-owner': '2022-11-20', 'demo-nv01': '2022-12-20', 'demo-warehouse': '2022-12-20', 'demo-nv03': '2023-03-10', 'demo-nv02': '2023-06-25', 'demo-content': '2024-03-04'}
RETURN_REASONS = [('defective', 'Máy lỗi khi khởi động, đã kiểm tra xác nhận lỗi phần cứng; hoàn tiền về nguồn thanh toán.'),
                  ('defective', 'Màn hình có điểm chết, đã kiểm tra và xác nhận lỗi nhà sản xuất.'),
                  ('defective', 'Pin sạc không vào, đã thử với sạc chuẩn; lỗi phần cứng.'),
                  ('wrong_item', 'Giao nhầm màu so với đơn; khách trả lại nguyên hộp, hoàn tiền.')]


def ascii_slug(text):
    text = text.replace('Đ', 'D').replace('đ', 'd')
    return ''.join(c for c in unicodedata.normalize('NFKD', text) if not unicodedata.combining(c)).lower().replace(' ', '')


def day(s):
    y, m, d = map(int, s.split('-'))
    return dt.datetime(y, m, d, tzinfo=VN)


def money(amount, category):
    step = 100_000 if amount >= 2_000_000 else 10_000
    return int(round(amount / step) * step)


class History:
    def __init__(self, db, cutoff, seed):
        self.db, self.cutoff, self.r = db, cutoff, random.Random(seed)
        raw = psql(db, """SELECT json_agg(x) FROM (SELECT v.id,v.product_id,v.sku,v.price_vnd,v.tracking_mode,v.care_fee_vnd,v.options,p.model_code,c.slug category,
            COALESCE(t.name,p.model_code) name FROM product_variants v JOIN products p ON p.id=v.product_id JOIN categories c ON c.id=p.category_id
            LEFT JOIN product_translations t ON t.product_id=p.id AND t.locale='vi' WHERE p.model_code NOT LIKE 'E2E%') x""")
        self.variants = [v for v in json.loads(raw) if v['model_code'] in LAUNCH]
        for v in self.variants: v['sku'] = v['sku'].replace('-DEMO', '')
        self.hash = psql(db, "SELECT password_hash FROM \"user\" WHERE id='demo-customer'")
        self.warehouse = psql(db, "SELECT id FROM warehouses ORDER BY code='MAIN' DESC LIMIT 1")
        if psql(db, f"SELECT count(*) FROM app_settings WHERE key='{MARKER}'") != '0':
            raise SystemExit('History already seeded in ' + db)
        self.rows = {}  # table -> (columns, list of tuples)
        self.updates = []
        self.customers = []
        self.invoice_no = {}
        self.order_no = {}
        self.month_units = {}  # (yyyy-mm, variant id) -> list of unit keys needing stock
        self.serials = set()
        self.promos = {}

    # ------------------------------------------------------------ output helpers
    def add(self, table, **row):
        cols, data = self.rows.setdefault(table, (list(row), []))
        data.append(tuple(row[c] for c in cols))

    @staticmethod
    def lit(v):
        if v is None: return 'NULL'
        if isinstance(v, Raw): return str(v)
        if isinstance(v, bool): return 'true' if v else 'false'
        if isinstance(v, int): return str(v)
        if isinstance(v, dt.datetime): return "'" + v.isoformat() + "'"
        if isinstance(v, dt.date): return "'" + v.isoformat() + "'"
        if isinstance(v, (dict, list)): v = json.dumps(v, ensure_ascii=False)
        return "'" + str(v).replace("'", "''") + "'"

    def sql(self):
        order = ['user', 'customer_profiles', 'addresses', 'store_credit_accounts', 'loyalty_accounts', 'suppliers', 'promotions', 'promotion_versions', 'promotion_targets',
                 'warranty_plans', 'warranty_plan_versions', 'purchase_orders', 'purchase_order_items', 'goods_receipts', 'goods_receipt_items', 'inventory_lots',
                 'inventory_units', 'inventory_identifiers', 'orders', 'order_items', 'order_item_unit_amounts', 'inventory_reservations', 'inventory_allocations',
                 'promotion_redemptions', 'order_adjustments', 'payment_attempts', 'payment_receipts', 'order_tender_allocations', '#orders',
                 'invoices', 'invoice_items', '#invoices', 'shipments', 'shipment_events', 'stock_movements', 'warranty_entitlements',
                 'return_requests', 'return_items', 'return_item_units', 'credit_notes', 'credit_note_items', 'credit_note_item_units', '#credit_notes',
                 'refunds', 'refund_allocations', 'loyalty_entries', 'audit_events', 'app_settings']
        out = ['BEGIN;', "SELECT set_config('botzone.actor_role','owner',true);"] + self.tidy()
        for table in order:
            if table.startswith('#'):
                out.extend(u for t, u in self.updates if t == table[1:])
                continue
            if table not in self.rows: continue
            cols, data = self.rows[table]
            conflict = ' ON CONFLICT DO NOTHING' if table in ('warranty_plans', 'warranty_plan_versions') else ''
            for i in range(0, len(data), 400):
                values = ',\n'.join('(' + ','.join(self.lit(v) for v in row) + ')' for row in data[i:i + 400])
                out.append(f'INSERT INTO "{table}" ({",".join(chr(34) + c + chr(34) for c in cols)}) VALUES\n{values}{conflict};')
        out.extend(self.finish())
        out.append('COMMIT;')
        return '\n'.join(out) + '\n'

    @staticmethod
    def finish():
        """After the history is in: the fixture orders take numbers of the app's form after that day's orders, and their parcels
        GHN numbers. Issued invoices and credit notes keep their numbers and the staff names they were issued with: the database
        guards them, so staff names stay as they are everywhere else too."""
        out = []
        out.append("""CREATE TEMP TABLE fixture_numbers ON COMMIT DROP AS
  SELECT o.id, o.order_no AS old_no,
         'BZ' || to_char(o.created_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYMMDD') || '-' ||
         lpad((coalesce((SELECT max(substring(x.order_no from 10)::int) FROM orders x
                         WHERE x.order_no LIKE 'BZ' || to_char(o.created_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYMMDD') || '-%'), 0)
               + row_number() OVER (PARTITION BY to_char(o.created_at AT TIME ZONE 'Asia/Ho_Chi_Minh', 'YYMMDD') ORDER BY o.created_at, o.order_no))::text, 3, '0') AS new_no
  FROM orders o WHERE o.order_no LIKE 'DEMO-%';""")
        out.append("UPDATE orders o SET order_no = m.new_no FROM fixture_numbers m WHERE m.id = o.id;")
        out.append("""UPDATE audit_events a SET after_data = replace(a.after_data::text, '"' || m.old_no || '"', '"' || m.new_no || '"')::jsonb
  FROM fixture_numbers m WHERE a.after_data::text LIKE '%"' || m.old_no || '"%';""")
        out.append("""UPDATE shipments s SET tracking_no = 'GHN' || replace(replace(o.order_no, 'BZ', ''), '-', '') || substr(s.id::text, 1, 2)
  FROM orders o WHERE o.id = s.order_id AND s.tracking_no LIKE 'DEMO-%';""")
        return out

    def tidy(self):
        """Make what was already there read like a running shop: no "demo" or "mô phỏng" on goods, suppliers or deliveries."""
        q = self.lit
        out = ["UPDATE product_variants SET sku=replace(sku,'-DEMO','') WHERE sku LIKE '%-DEMO';",
               "UPDATE products SET specs=specs-'priceDisclosure'-'fixture' WHERE specs ? 'priceDisclosure' OR specs ? 'fixture';",
               "UPDATE suppliers SET code='NCC-PHUONGNAM',name='Công ty CP Công nghệ Phương Nam',contact='muahang@phuongnam.botzone.local · 028 3620 7799' WHERE code='DEMO-SUPPLIER';"]
        for code, (vi, en) in DESCRIPTIONS.items():
            for locale, text in (('vi', vi), ('en', en)):
                out.append(f"UPDATE product_translations t SET description={q(text)} FROM products p WHERE p.id=t.product_id AND p.model_code={q(code)} AND t.locale='{locale}';")
        for uid, joined in STAFF_JOINED.items():
            out.append(f"UPDATE \"user\" SET created_at={q(day(joined) + dt.timedelta(hours=9))} WHERE id={q(uid)} AND created_at>'2026-01-01';")
        # The first fixture orders were left on the road for years: they arrived two days after handoff.
        out.append("""WITH s AS (SELECT o.id,o.order_no,sh.id ship,sh.created_at+interval '2 days' d FROM orders o JOIN shipments sh ON sh.order_id=o.id
             WHERE o.order_no LIKE 'DEMO-G%' AND o.order_status='handed_off')
           INSERT INTO shipment_events(shipment_id,status,occurred_at,event_key) SELECT ship,'delivered',d,'history:fixture-delivered:'||order_no FROM s;""")
        out.append("""INSERT INTO payment_attempts(id,order_id,method,status,requested_amount_vnd,request_key,created_at)
           SELECT gen_random_uuid(),o.id,'cod','success',o.total_vnd,'history:fixture-cod:'||o.order_no,sh.created_at+interval '2 days' FROM orders o JOIN shipments sh ON sh.order_id=o.id
           WHERE o.order_no LIKE 'DEMO-G%' AND o.order_status='handed_off' AND o.payment_method='cod' AND NOT EXISTS(SELECT 1 FROM payment_receipts r WHERE r.order_id=o.id);""")
        out.append("""INSERT INTO payment_receipts(id,order_id,payment_attempt_id,tender_kind,amount_vnd,received_at,source_event_key)
           SELECT gen_random_uuid(),a.order_id,a.id,'cash_demo',a.requested_amount_vnd,a.created_at,'history:fixture-cash:'||a.request_key FROM payment_attempts a WHERE a.request_key LIKE 'history:fixture-cod:%';""")
        out.append("""INSERT INTO order_tender_allocations(id,order_item_unit_amount_id,receipt_id,amount_vnd)
           SELECT gen_random_uuid(),u.id,r.id,u.cash_planned_vnd FROM payment_receipts r JOIN order_items i ON i.order_id=r.order_id JOIN order_item_unit_amounts u ON u.order_item_id=i.id
           WHERE r.source_event_key LIKE 'history:fixture-cash:%' AND u.cash_planned_vnd>0;""")
        out.append("""UPDATE warranty_entitlements e SET state='active',starts_on=(sh.created_at+interval '2 days'+interval '12 months')::date,ends_on=(sh.created_at+interval '2 days'+interval '24 months')::date
           FROM order_item_unit_amounts u JOIN order_items i ON i.id=u.order_item_id JOIN orders o ON o.id=i.order_id JOIN shipments sh ON sh.order_id=o.id
           WHERE e.order_item_unit_amount_id=u.id AND e.state='pending' AND o.order_no LIKE 'DEMO-G%' AND o.order_status='handed_off';""")
        out.append("UPDATE shipments SET status='delivered' WHERE status='handed_off' AND order_id IN (SELECT id FROM orders WHERE order_no LIKE 'DEMO-G%' AND order_status='handed_off');")
        out.append("""UPDATE orders o SET order_status='completed',delivered_at=sh.created_at+interval '2 days' FROM shipments sh
           WHERE sh.order_id=o.id AND o.order_no LIKE 'DEMO-G%' AND o.order_status='handed_off';""")
        return out

    def bulk_update(self, table, column, cast, pairs):
        for i in range(0, len(pairs), 500):
            vals = ','.join(f"('{k}'::uuid,{self.lit(v)}{cast})" for k, v in pairs[i:i + 500])
            self.updates.append((table, f'UPDATE {table} t SET {column}=v.x FROM (VALUES {vals}) v(id,x) WHERE t.id=v.id;'))

    # ------------------------------------------------------------ calendar
    def weight(self, d, phone):
        w = MONTH[d.month] * WEEKDAY[d.weekday()]
        tet = day(TET[d.year]) if d.year in TET else None
        if tet:
            delta = (d - tet).days
            if -21 <= delta < 0: w *= 1.35
            elif 0 <= delta <= 5: w *= .22
            elif 6 <= delta <= 12: w *= .75
        if d.month == 11 and d.day == 11: w *= 1.9
        bf = dt.datetime(d.year, 11, 1, tzinfo=VN)
        bf += dt.timedelta(days=(4 - bf.weekday()) % 7 + 21)
        if 0 <= (d - bf).days <= 3: w *= 1.7
        if phone:
            for code in ('P15', 'P16', 'P17', 'P18PRO'):
                delta = (d - day(LAUNCH[code])).days
                if 0 <= delta < 21: w *= 1.75
        return w

    def daily_rates(self):
        rates = {}
        for year in range(2023, self.cutoff.year + 1):
            days = [dt.datetime(year, 1, 1, tzinfo=VN) + dt.timedelta(days=i) for i in range(366 if year % 4 == 0 else 365)]
            for kind, target in (('phone', PHONES), ('other', OTHERS)):
                raw = [self.weight(d, kind == 'phone') for d in days]
                scale = target[year] / sum(raw)
                for d, w in zip(days, raw):
                    rates[(d.date(), kind)] = w * scale
        return rates

    # ------------------------------------------------------------ choices
    def launched(self, v, at):
        return day(LAUNCH[v['model_code']]) <= at

    def age_weight(self, v, at):
        months = (at - day(LAUNCH[v['model_code']])).days / 30.4
        w = 1.0 if months < 12 else .55 if months < 24 else .28 if months < 36 else .12 if months < 48 else .05
        if v['model_code'] == 'P18MAX': w *= .85
        if v['model_code'] == 'DUO': w *= .4
        if '-512' in v['sku']: w *= .45
        return w

    def pick(self, items, weights):
        return self.r.choices(items, weights=weights, k=1)[0]

    def phone(self, at):
        pool = [v for v in self.variants if v['category'] == 'iphone' and self.launched(v, at)]
        return self.pick(pool, [self.age_weight(v, at) for v in pool])

    def other(self, at):
        pool = [v for v in self.variants if v['category'] != 'iphone' and self.launched(v, at) and v['model_code'] != 'CASE18MAX']
        cats = sorted({v['category'] for v in pool})
        cat = self.pick(cats, [CATEGORY_SHARE.get(c, .01) for c in cats])
        pool = [v for v in pool if v['category'] == cat]
        return self.pick(pool, [self.age_weight(v, at) for v in pool])

    def price(self, v, at):
        years = max(0.0, (self.cutoff - at).days / 365)
        return money(v['price_vnd'] * min(1.55, 1 + PRICE_DRIFT[v['category']] * years), v['category'])

    def cost(self, v, at):
        return int(round(self.price(v, at) * COST_RATIO[v['category']] / 1000) * 1000)

    # ------------------------------------------------------------ people
    def person(self):
        female = self.r.random() < .46
        mid = self.r.choice(FEMALE_MID if female else MALE_MID)
        return f"{self.r.choice(SURNAMES)} {mid} {self.r.choice(FEMALE if female else MALE)}"

    def customer(self, at):
        repeat = {2023: .10, 2024: .2, 2025: .26, 2026: .31}[at.year]
        if self.customers and self.r.random() < repeat:
            return self.r.choice(self.customers)
        name = self.person()
        n = len(self.customers) + 1
        email = f"{ascii_slug(name)}{self.r.randint(10, 99)}.{n}@botzone.local"
        phone = self.r.choice(['09', '03', '07', '08']) + ''.join(str(self.r.randint(0, 9)) for _ in range(8))
        place = self.pick(PLACES, [p[1] for p in PLACES])
        address = {'recipient': name, 'phone': phone, 'province': place[0], 'ward': self.r.choice(place[2]),
                   'addressLine': f"{self.r.randint(1, 420)}{self.r.choice(['', '', '', '/' + str(self.r.randint(2, 40))])} Đường {self.r.choice(place[3])}", 'country': 'VN'}
        cid = U('customer', n)
        joined = at - dt.timedelta(minutes=self.r.randint(3, 50))
        self.add('user', id=cid, name=name, email=email, email_verified=self.r.random() < .7, created_at=joined, updated_at=joined, access_failed_count=0,
                 concurrency_stamp=U('stamp', cid), lockout_enabled=True, normalized_email=email.upper(), normalized_user_name=email.upper(), password_hash=self.hash,
                 password_reset_required=False, phone_number=phone, phone_number_confirmed=False, security_stamp=U('security', cid), two_factor_enabled=False, user_name=email)
        self.add('customer_profiles', user_id=cid, display_name=name, phone=phone)
        self.add('addresses', id=U('address', cid), user_id=cid, recipient=name, phone=phone, province=address['province'], ward=address['ward'], address_line=address['addressLine'], is_default=True)
        self.add('store_credit_accounts', user_id=cid)
        c = {'id': cid, 'name': name, 'email': email, 'phone': phone, 'address': address, 'days': place[4], 'points': 0, 'spend': 0}
        self.customers.append(c)
        return c

    def staff(self, at):
        pool = [s for s in STAFF if day(s[3]) <= at and (s[4] is None or at < day(s[4]))]
        if self.r.random() < (.12 if at.year == 2023 else .06):
            return ('demo-owner', 'Chủ cửa hàng BotZone', 'OWNER')
        s = self.pick(pool, [s[5] for s in pool])
        return s[:3]

    # ------------------------------------------------------------ time
    def at_hour(self, d):
        hour = self.pick(list(range(7, 24)), [.3, .8, 1.2, 1.5, 1.8, 1.9, 1.5, 1.2, 1.1, 1.2, 1.3, 1.5, 1.9, 2.2, 2.1, 1.6, .7])
        return d.replace(hour=hour, minute=self.r.randint(0, 59), second=self.r.randint(0, 59))

    def work(self, t, low, high):
        """t plus low..high minutes of working time (8:00–21:00)."""
        t = t + dt.timedelta(minutes=self.r.uniform(low, high))
        if t.hour >= 21 or t.hour < 8:
            nxt = t if t.hour < 8 else t + dt.timedelta(days=1)
            t = nxt.replace(hour=8, minute=0, second=0) + dt.timedelta(minutes=self.r.uniform(5, 90))
        return t

    # ------------------------------------------------------------ the shop
    def campaigns(self):
        cats = {v['category'] for v in self.variants}
        for code, name, kind, value, cap, minimum, start, end, scope in CAMPAIGNS:
            pid, vid = U('promo', code), U('promo-version', code)
            self.add('promotions', id=pid, code_normalized=code, active=True, max_uses=800, max_uses_per_customer=1, name=name)
            self.add('promotion_versions', id=vid, promotion_id=pid, version_no=1, discount_type=kind, value=value, max_discount_vnd=cap, min_purchase_vnd=minimum,
                     starts_at=day(start), ends_at=day(end) + dt.timedelta(days=1), all_products=scope is None)
            for target in scope or []:
                if target.startswith('@'):
                    cid = psql(self.db, f"SELECT id FROM categories WHERE slug='{target[1:]}'")
                    self.add('promotion_targets', id=U('promo-target', code, target), promotion_version_id=vid, variant_id=None, product_id=None, category_id=cid, excluded=False)
                else:
                    product = next(v['product_id'] for v in self.variants if v['model_code'] == target)
                    self.add('promotion_targets', id=U('promo-target', code, target), promotion_version_id=vid, variant_id=None, product_id=product, category_id=None, excluded=False)
            self.promos[code] = (pid, vid, kind, value, cap, minimum, day(start), day(end) + dt.timedelta(days=1), scope)

    def voucher(self, at, lines, customer):
        live = [c for c, p in self.promos.items() if p[6] <= at < p[7]]
        if not live: return None
        code = live[0]
        pid, vid, kind, value, cap, minimum, _, _, scope = self.promos[code]
        if (code, customer['id']) in self.used: return None
        def covers(v):
            return scope is None or v['model_code'] in scope or '@' + v['category'] in scope
        eligible = [l for l in lines if l['type'] == 'product' and covers(l['v'])]
        base = sum(l['price'] * l['qty'] for l in eligible)
        if not eligible or base < max(minimum, 1): return None
        if self.r.random() > (.8 if code.startswith('LENDOI') else .55): return None
        amount = min(cap, base * value // 100) if kind == 'percentage' else min(value, base)
        amount = amount // 1000 * 1000
        if amount <= 0: return None
        self.used.add((code, customer['id']))
        return code, amount, eligible

    def order_lines(self, at, kind):
        lines = []
        if kind == 'phone':
            v = self.phone(at)
            lines.append({'type': 'product', 'v': v, 'qty': 2 if self.r.random() < .04 else 1})
            if self.r.random() < .28 and v['care_fee_vnd']: lines.append({'type': 'warranty', 'parent': 0})
            if self.r.random() < .33:
                pool = [x for x in self.variants if x['category'] == 'accessories' and self.launched(x, at) and (x['model_code'] != 'CASE18MAX' or v['model_code'] == 'P18MAX')]
                weights = [4 if x['model_code'] == 'CASE18MAX' else 3 if x['model_code'] == 'POWER20' else 2 if x['model_code'] == 'CABLE60' else 1 for x in pool]
                lines.append({'type': 'product', 'v': self.pick(pool, weights), 'qty': 1})
            if self.r.random() < .06:
                pool = [x for x in self.variants if x['category'] == 'airpods' and self.launched(x, at)]
                lines.append({'type': 'product', 'v': self.pick(pool, [self.age_weight(x, at) for x in pool]), 'qty': 1})
        else:
            v = self.other(at)
            qty = 1 if v['category'] != 'accessories' else self.pick([1, 2, 3, 4], [80, 14, 4, 2])
            lines.append({'type': 'product', 'v': v, 'qty': qty})
            if v['tracking_mode'] == 'serialized' and v['care_fee_vnd'] and self.r.random() < (.18 if v['category'] in ('ipad', 'mac', 'watch', 'vision') else .08):
                lines.append({'type': 'warranty', 'parent': 0})
            if self.r.random() < .12:
                pool = [x for x in self.variants if x['category'] == 'accessories' and self.launched(x, at) and x['id'] != v['id'] and x['model_code'] != 'CASE18MAX']
                lines.append({'type': 'product', 'v': self.pick(pool, [1] * len(pool)), 'qty': 1})
        for l in lines:
            if l['type'] == 'product': l['price'] = self.price(l['v'], at)
            else:
                parent = lines[l['parent']]
                l['v'], l['qty'], l['price'] = parent['v'], parent['qty'], parent['v']['care_fee_vnd']
        return lines

    def method(self, at, total):
        cod = {2023: .52, 2024: .45, 2025: .38, 2026: .33}[at.year] * (.55 if total > 30_000_000 else 1)
        if self.r.random() < cod: return 'cod'
        return self.pick(['banking', 'momo', 'visa'], [55, 21, 24])

    def place(self, at, kind):
        r = self.r
        customer = self.customer(at)
        lines = self.order_lines(at, kind)
        voucher = self.voucher(at, lines, customer)
        goods = sum(l['price'] * l['qty'] for l in lines)
        if goods < 2_000_000: lines.append({'type': 'shipping', 'v': None, 'qty': 1, 'price': 30_000})
        # voucher shared over the covered product units, in proportion to their price
        unit_voucher = {}
        if voucher:
            code, amount, eligible = voucher
            units = [(id(l), i) for l in eligible for i in range(l['qty'])]
            base = sum(l['price'] * l['qty'] for l in eligible)
            given = 0
            for n, (lid, i) in enumerate(units):
                line = next(l for l in eligible if id(l) == lid)
                share = amount - given if n == len(units) - 1 else amount * line['price'] // base
                unit_voucher[(lid, i)] = share
                given += share
        total = sum(l['price'] * l['qty'] for l in lines) - (voucher[1] if voucher else 0)
        method = self.method(at, total)
        prefix = 'BZ' + at.strftime('%y%m%d')
        self.order_no[prefix] = self.order_no.get(prefix, 0) + 1
        no = f'{prefix}-{self.order_no[prefix]:03d}'
        oid = U('order', no)
        hold = {'cod': 1440, 'banking': 30, 'momo': 15, 'visa': 15}[method]

        # what happened to it
        outcome = 'completed'
        x = r.random()
        if method == 'cod':
            if x < .035: outcome = 'cancelled_by_customer'
            elif x < .042: outcome = 'cancelled_by_shop'
        else:
            if x < (.05 if method == 'banking' else .03): outcome = 'expired'
            elif x < (.065 if method == 'banking' else .045): outcome = 'cancelled_by_customer'
        paid_at = at + dt.timedelta(minutes=r.uniform(1, min(hold - 1, 12))) if method != 'cod' and outcome == 'completed' else None
        confirm = self.work(paid_at or at, 4, 75) if outcome in ('completed', 'cancelled_by_shop') else None
        handoff = self.work(confirm, 50, 260) if outcome == 'completed' else None
        transit = handoff + dt.timedelta(minutes=r.uniform(40, 200)) if handoff else None
        delivered = None
        if transit:
            lo, hi = customer['days']
            delivered = transit + dt.timedelta(days=r.uniform(lo, hi))
            delivered = delivered.replace(hour=r.randint(9, 19), minute=r.randint(0, 59))
            if delivered < transit: delivered = transit + dt.timedelta(hours=r.uniform(2, 5))
        cancelled_at = None
        if outcome == 'cancelled_by_customer': cancelled_at = at + dt.timedelta(minutes=r.uniform(3, min(hold, 600)))
        if outcome == 'cancelled_by_shop': cancelled_at = confirm + dt.timedelta(minutes=r.uniform(20, 180))
        # orders still moving at the cut-off stop at the step they had reached
        status = {'completed': 'completed', 'expired': 'expired', 'cancelled_by_customer': 'cancelled', 'cancelled_by_shop': 'cancelled'}[outcome]
        cut = self.cutoff
        if outcome == 'completed':
            if confirm > cut: status, confirm, handoff, transit, delivered = 'pending', None, None, None, None
            elif handoff > cut: status, handoff, transit, delivered = 'confirmed', None, None, None
            elif delivered > cut: status, delivered = 'handed_off', None
            if transit and transit > cut: transit = None
            if paid_at and paid_at > cut: paid_at = None
            if status == 'pending' and method != 'cod' and paid_at is None and at + dt.timedelta(minutes=hold) < cut: status = 'expired'
        elif outcome == 'expired' and at + dt.timedelta(minutes=hold) > cut: status = 'pending'
        elif cancelled_at and cancelled_at > cut:
            status = 'pending' if outcome == 'cancelled_by_customer' or confirm > cut else 'confirmed'
            if confirm and confirm > cut: confirm = None
        staff = self.staff(confirm or at) if confirm else None

        self.add('orders', id=oid, order_no=no, customer_id=customer['id'], responsible_staff_id=staff[0] if staff else None, order_status='building', payment_method=method,
                 address_snapshot=customer['address'], total_vnd=total, currency='VND', exchange_rate_vnd=25000,
                 policy_snapshot={'returnDays': 14, 'shippingVnd': '30000', 'pointsPerVnd': '100000', 'pointValueVnd': '1000', 'freeShippingVnd': '2000000', 'maxPointsPercent': 5, 'loyaltyMultiplier': '1'},
                 expires_at=at + dt.timedelta(minutes=hold), created_at=at, delivered_at=delivered if status == 'completed' else None)
        self.status_updates.append((oid, status))
        self.audit(customer['id'], 'place_order', None, {'orderId': oid, 'orderNo': no}, at)

        unit_rows = []  # (unit id, line, ordinal, net)
        product_units = {}
        for n, l in enumerate(lines, 1):
            item = U('item', no, n)
            l['item'] = item
            v = l['v']
            vouch = sum(unit_voucher.get((id(l), i), 0) for i in range(l['qty'])) if l['type'] == 'product' else 0
            if l['type'] == 'product':
                snap = {'sku': v['sku'], 'name': v['name'], 'options': v['options'], 'carePolicy': None, 'standardWarrantyMonths': 12}
            elif l['type'] == 'warranty':
                snap = {'sku': v['sku'], 'name': 'BotZone Care · ' + v['name'], 'options': v['options'],
                        'carePolicy': {'coverage': 'hardware', 'exclusions': ['liquid', 'accidental'], 'termMonths': 12, 'resolution': ['repair', 'same_sku_replace', 'original_net_refund']},
                        'standardWarrantyMonths': 12}
            else:
                snap = {'sku': 'shipping', 'name': 'Giao hàng Việt Nam', 'options': None, 'carePolicy': None, 'standardWarrantyMonths': 0}
            parent = lines[l['parent']]['item'] if l['type'] == 'warranty' else None
            self.add('order_items', id=item, order_id=oid, line_no=n, line_type=l['type'], product_id=v['product_id'] if v else None, variant_id=v['id'] if v else None,
                     parent_item_id=parent, quantity=l['qty'], unit_price_vnd=l['price'], voucher_discount_vnd=vouch, points_discount_vnd=0,
                     net_amount_vnd=l['price'] * l['qty'] - vouch, snapshot=snap)
            for i in range(l['qty']):
                uid = U('unit', no, n, i + 1)
                uv = unit_voucher.get((id(l), i), 0) if l['type'] == 'product' else 0
                net = l['price'] - uv
                parent_unit = U('unit', no, l['parent'] + 1, i + 1) if l['type'] == 'warranty' else None
                self.add('order_item_unit_amounts', id=uid, order_item_id=item, unit_ordinal=i + 1, parent_unit_amount_id=parent_unit, gross_vnd=l['price'],
                         voucher_discount_vnd=uv, redeemed_points=0, points_discount_vnd=0, net_amount_vnd=net, credit_planned_vnd=0, cash_planned_vnd=net, point_value_vnd=1000)
                unit_rows.append((uid, l, i, net))
                if l['type'] == 'product': product_units[uid] = l
            if l['type'] == 'product':
                res = {'completed': 'consumed', 'handed_off': 'consumed', 'pending': 'active', 'confirmed': 'active', 'expired': 'expired', 'cancelled': 'released'}[status]
                self.add('inventory_reservations', id=U('reservation', no, n), order_item_id=item, variant_id=v['id'], quantity=l['qty'], expires_at=at + dt.timedelta(minutes=hold), status=res)

        if voucher:
            code, amount, _ = voucher
            pid, vid = self.promos[code][0], self.promos[code][1]
            red = U('redemption', no)
            self.add('promotion_redemptions', id=red, promotion_id=pid, promotion_version_id=vid, customer_id=customer['id'], order_id=oid,
                     status='consumed' if status in ('completed', 'handed_off', 'confirmed') else 'reserved' if status == 'pending' else 'released', amount_vnd=amount,
                     expires_at=at + dt.timedelta(minutes=hold), idempotency_key='history:promo:' + no)
            for l in lines:
                if l['type'] != 'product': continue
                part = sum(unit_voucher.get((id(l), i), 0) for i in range(l['qty']))
                if part: self.add('order_adjustments', id=U('adjustment', no, l['item']), order_item_id=l['item'], kind='voucher', promotion_redemption_id=red, amount_vnd=part, source_event_key=f'history:voucher:{no}:{l["item"]}')

        # stock: units are held from placing; cancelled and expired orders give theirs back, so they need none from history
        holds = status in ('completed', 'handed_off', 'confirmed', 'pending')
        units_for = {}
        if holds:
            month = (at.year, at.month)
            for uid, l in product_units.items():
                key = (month, l['v']['id'])
                self.month_units.setdefault(key, []).append((uid, l['item'], status in ('completed', 'handed_off'), handoff))
                units_for[uid] = key

        # payment
        receipt = None
        if method != 'cod':
            if paid_at:
                if r.random() < .05:
                    self.add('payment_attempts', id=U('attempt-failed', no), order_id=oid, method=method, status='failed', requested_amount_vnd=total, request_key='history:failed:' + no, created_at=at + dt.timedelta(minutes=.5))
                attempt = U('attempt', no)
                self.add('payment_attempts', id=attempt, order_id=oid, method=method, status='success', requested_amount_vnd=total, request_key='history:pay:' + no, created_at=paid_at - dt.timedelta(minutes=r.uniform(.3, 1.5)))
                self.audit(customer['id'], 'record_payment', {'id': attempt, 'method': method, 'status': 'pending', 'order_id': oid}, {'status': 'success'}, paid_at)
                receipt = (U('receipt', no), attempt, paid_at)
            elif status == 'expired':
                if r.random() < .4:
                    self.add('payment_attempts', id=U('attempt', no), order_id=oid, method=method, status='expired', requested_amount_vnd=total, request_key='history:pay:' + no, created_at=at + dt.timedelta(minutes=1))
        elif status == 'completed':
            attempt = U('attempt', no)
            self.add('payment_attempts', id=attempt, order_id=oid, method='cod', status='success', requested_amount_vnd=total, request_key='history:pay:' + no, created_at=delivered)
            self.audit(staff[0], 'record_payment', {'id': attempt, 'method': 'cod', 'status': 'pending', 'order_id': oid}, {'status': 'success'}, delivered + dt.timedelta(minutes=1))
            receipt = (U('receipt', no), attempt, delivered + dt.timedelta(minutes=1))
        if receipt and total > 0:
            rid, attempt, when = receipt
            self.add('payment_receipts', id=rid, order_id=oid, payment_attempt_id=attempt, tender_kind='cash_demo', amount_vnd=total, received_at=when, source_event_key='history:receipt:' + no)
            for uid, l, i, net in unit_rows:
                if net > 0: self.add('order_tender_allocations', id=U('tender', uid), order_item_unit_amount_id=uid, receipt_id=rid, amount_vnd=net)

        if confirm and status != 'pending':
            self.audit(staff[0], 'confirm_order', {'id': oid, 'order_no': no, 'order_status': 'pending', 'payment_method': method}, {'status': 'confirmed'}, confirm)
        if status == 'cancelled':
            self.audit(customer['id'] if outcome == 'cancelled_by_customer' else staff[0], 'cancel_order', {'id': oid, 'order_no': no}, {'status': 'cancelled'}, cancelled_at)

        # invoice and shipment at handoff
        if handoff:
            iid = U('invoice', no)
            self.invoice_no[handoff.year] = self.invoice_no.get(handoff.year, 0) + 1
            inv_no = f'BZ-HD-{handoff.year}-{self.invoice_no[handoff.year]:05d}'
            subtotal = sum(l['price'] * l['qty'] for l in lines)
            self.add('invoices', id=iid, invoice_no=None, order_id=oid, lifecycle='draft', issued_at=None, customer_id=customer['id'], responsible_staff_id=staff[0], issued_by_user_id=None,
                     currency='VND', subtotal_vnd=subtotal, discount_total_vnd=subtotal - total, grand_total_vnd=total,
                     customer_snapshot={'name': customer['name'], 'email': customer['email']}, staff_snapshot={'name': staff[1], 'staff_code': staff[2]})
            for n, l in enumerate(lines, 1):
                v = l['v']
                vouch = sum(unit_voucher.get((id(l), i), 0) for i in range(l['qty'])) if l['type'] == 'product' else 0
                self.add('invoice_items', id=U('invoice-item', no, n), invoice_id=iid, order_id=oid, order_item_id=l['item'], line_no=n, line_type=l['type'],
                         product_id=v['product_id'] if v else None, variant_id=v['id'] if v else None,
                         parent_invoice_item_id=U('invoice-item', no, l['parent'] + 1) if l['type'] == 'warranty' else None,
                         sku_snapshot=v['sku'] if v else 'shipping', name_snapshot=('BotZone Care · ' + v['name']) if l['type'] == 'warranty' else v['name'] if v else 'Giao hàng Việt Nam',
                         variant_snapshot=(v['options'] or {}) if v else {}, quantity=l['qty'], unit_price_vnd=l['price'], voucher_discount_vnd=vouch, points_discount_vnd=0,
                         net_amount_vnd=l['price'] * l['qty'] - vouch)
            self.invoice_issue.append((iid, inv_no, handoff))
            ship = U('shipment', no)
            self.add('shipments', id=ship, order_id=oid, tracking_no='GHN' + str(int(uuid.UUID(ship)) % 10**10).zfill(10), status='delivered' if delivered else 'in_transit' if transit else 'handed_off', retry_of=None, created_at=handoff)
            self.add('shipment_events', id=U('ship-event', no, 'handoff'), shipment_id=ship, status='handed_off', occurred_at=handoff, event_key='history:handoff:' + no)
            self.audit('demo-warehouse', 'handoff', {'id': oid, 'order_no': no, 'order_status': 'confirmed'}, {'invoiceId': iid, 'invoiceNo': inv_no}, handoff)
            if transit:
                self.add('shipment_events', id=U('ship-event', no, 'transit'), shipment_id=ship, status='in_transit', occurred_at=transit, event_key='history:transit:' + no)
            if delivered:
                self.add('shipment_events', id=U('ship-event', no, 'delivered'), shipment_id=ship, status='delivered', occurred_at=delivered, event_key='history:delivered:' + no)
                self.audit(staff[0], 'shipment_event', {'id': oid, 'order_no': no, 'order_status': 'handed_off'}, {'status': 'delivered'}, delivered)

        # BotZone Care starts when the standard warranty ends
        if delivered:
            for uid, l, i, net in unit_rows:
                if l['type'] != 'warranty': continue
                fee = l['price']
                start = delivered.date()
                start = dt.date(start.year + 1, start.month, min(start.day, 28))
                end = dt.date(start.year + 1, start.month, start.day)
                covered = U('unit', no, l['parent'] + 1, i + 1)
                self.care_plans.add(fee)
                self.add('warranty_entitlements', id=U('care', uid), order_item_unit_amount_id=covered,
                         plan_version_id=Raw(f"(SELECT v.id FROM warranty_plan_versions v JOIN warranty_plans p ON p.id=v.plan_id WHERE p.code='CARE-{fee}' AND v.version_no=1)"),
                         inventory_unit_id=U('stock', covered), starts_on=start, ends_on=end,
                         state='active' if end > self.cutoff.date() else 'expired', used=False)

        # a few come back inside the return window
        if delivered and status == 'completed':
            returnable = [(uid, l) for uid, l in product_units.items() if l['price'] >= 500_000 and not any(x['type'] == 'warranty' and x['parent'] == lines.index(l) for x in lines)]
            if returnable and r.random() < .016:
                uid, l = r.choice(returnable)
                asked = delivered + dt.timedelta(days=r.uniform(1, 12), hours=r.uniform(0, 6))
                if asked + dt.timedelta(days=2) < self.cutoff:
                    self.returns.append((no, oid, customer, uid, l, asked, receipt[0], lines.index(l) + 1))
                    self.returned.add(uid)
        if delivered and status == 'completed':
            self.earn.append((no, oid, customer, delivered, sum(net for uid, l, i, net in unit_rows if l['type'] == 'product'), product_units))

    def audit(self, actor, action, before, after, when):
        self.audits += 1
        self.add('audit_events', id=U('audit', self.audits), actor_user_id=actor, action=action, entity_type='command', entity_id=None,
                 before_data=before, after_data=after, reason='', occurred_at=when, correlation_id=U('correlation', self.audits))

    def stock(self):
        """Monthly purchase orders bring exactly what each month sold, received a few days before the month starts."""
        sup_of = {cat: s for s in SUPPLIERS for cat in s[4]}
        for s in SUPPLIERS:
            self.add('suppliers', id=U('supplier', s[0]), code=s[1], name=s[2], contact=s[3], active=True)
        by_month = {}
        for (month, vid), units in self.month_units.items():
            by_month.setdefault(month, {}).setdefault(vid, units)
        variant = {v['id']: v for v in self.variants}
        stock_of = {}
        for (year, mon) in sorted(by_month):
            first = dt.datetime(year, mon, 1, tzinfo=VN)
            received = first - dt.timedelta(days=self.r.randint(2, 4))
            received = received.replace(hour=self.r.randint(9, 15), minute=self.r.randint(0, 59))
            created = received - dt.timedelta(days=self.r.randint(5, 9), hours=self.r.randint(0, 5))
            groups = {}
            for vid, units in by_month[(year, mon)].items():
                groups.setdefault(sup_of[variant[vid]['category']][0], []).append((vid, units))
            for n, (sup, items) in enumerate(sorted(groups.items()), 1):
                code = f'PO-{year}{mon:02d}-{n:02d}'
                po, gr = U('po', code), U('gr', code)
                self.add('purchase_orders', id=po, supplier_id=U('supplier', sup), code=code, status='received', created_by='demo-warehouse', approved_by='demo-owner', created_at=created)
                self.add('goods_receipts', id=gr, purchase_order_id=po, receipt_no=f'GR-{year}{mon:02d}-{n:02d}', received_by='demo-warehouse', received_at=received, event_key='history:receipt:' + code)
                self.audit('demo-warehouse', 'receive_purchase', {'code': code}, {'receiptNo': f'GR-{year}{mon:02d}-{n:02d}'}, received)
                for vid, units in items:
                    v = variant[vid]
                    cost = self.cost(v, received)
                    pi, ri, lot = U('po-item', code, vid), U('gr-item', code, vid), U('lot', code, vid)
                    self.add('purchase_order_items', id=pi, purchase_order_id=po, variant_id=vid, quantity=len(units), unit_cost_vnd=cost)
                    self.add('goods_receipt_items', id=ri, receipt_id=gr, purchase_order_id=po, purchase_order_item_id=pi, received_qty=len(units), unit_cost_vnd=cost)
                    serial = v['tracking_mode'] == 'serialized'
                    unshipped = sum(1 for u in units if not u[2])
                    self.add('inventory_lots', id=lot, warehouse_id=self.warehouse, variant_id=vid, receipt_item_id=ri, received_at=received, unit_cost_vnd=cost,
                             qty_on_hand=unshipped, qty_reserved=0 if serial else unshipped)
                    self.add('stock_movements', id=U('move-receive', lot), variant_id=vid, lot_id=lot, unit_id=None, quantity_delta=len(units), kind='receive',
                             source_event_key='history:receive:' + lot, actor_user_id='demo-warehouse', reason='', created_at=received)
                    for k, (uid, item, shipped, handoff) in enumerate(units, 1):
                        unit = None
                        if serial:
                            unit = U('stock', uid)
                            self.add('inventory_units', id=unit, lot_id=lot, condition_status='new', custody_status='shipped' if shipped else 'reserved')
                            self.add('inventory_identifiers', id=U('serial', unit), inventory_unit_id=unit, kind='serial', normalized_value=self.serial())
                            if v['category'] == 'iphone':
                                self.add('inventory_identifiers', id=U('imei', unit), inventory_unit_id=unit, kind='imei', normalized_value=self.imei())
                        stock_of[uid] = unit
                        self.add('inventory_allocations', id=U('allocation', uid), order_item_id=item, order_item_unit_amount_id=uid, lot_id=lot, inventory_unit_id=unit, quantity=1,
                                 cost_vnd=cost, state='returned' if uid in self.returned else 'shipped' if shipped else 'reserved')
                        if shipped:
                            self.add('stock_movements', id=U('move-ship', uid), variant_id=vid, lot_id=lot, unit_id=unit, quantity_delta=-1, kind='ship',
                                     source_event_key='history:ship:' + uid, actor_user_id='demo-warehouse', reason='', created_at=handoff)
        self.stock_of = stock_of

    def serial(self):
        alphabet = 'ABCDEFGHJKLMNPQRSTUVWXYZ0123456789'
        while True:
            s = ''.join(self.r.choice(alphabet) for _ in range(10))
            if s not in self.serials:
                self.serials.add(s)
                return s

    def imei(self):
        while True:
            body = '35' + ''.join(str(self.r.randint(0, 9)) for _ in range(12))
            total = 0
            for i, ch in enumerate(reversed(body)):
                d = int(ch)
                if i % 2 == 0:
                    d *= 2
                    if d > 9: d -= 9
                total += d
            value = body + str((10 - total % 10) % 10)
            if value not in self.serials:
                self.serials.add(value)
                return value

    def after_sales(self):
        returned = set()
        for k, (no, oid, customer, uid, l, asked, receipt_id, line_no) in enumerate(self.returns, 1):
            reason, note = self.r.choice(RETURN_REASONS)
            inspected = self.work(asked + dt.timedelta(days=self.r.uniform(1, 2.5)), 10, 120)
            issued = self.work(inspected, 20, 180)
            rr, ri, cn, cni, rf = U('return', no), U('return-item', no), U('credit-note', no), U('credit-note-item', no), U('refund', no)
            self.add('return_requests', id=rr, order_id=oid, customer_id=customer['id'], state='credited', reason=reason, created_at=asked, inspection_result=note,
                     inspected_by='demo-warehouse', inspected_at=inspected, fee_vnd=0)
            self.add('return_items', id=ri, return_request_id=rr, order_id=oid, order_item_id=l['item'], qty=1, actual_received_identifier=None)
            self.add('return_item_units', return_item_id=ri, order_item_id=l['item'], order_item_unit_amount_id=uid, inventory_unit_id=self.stock_of.get(uid))
            amount = self.unit_net[uid]
            self.add('credit_notes', id=cn, credit_note_no=f'BZ-GG-{issued.year}-{k:04d}', invoice_id=U('invoice', no), order_id=oid, status='draft', issued_at=None,
                     return_request_id=rr, warranty_claim_id=None, shipment_id=None, reason='Trả hàng ' + ('lỗi phần cứng' if reason == 'defective' else 'giao nhầm hàng') + ' trong 14 ngày',
                     total_vnd=amount, approved_by_user_id='demo-owner', event_key='history:credit-note:' + no)
            self.add('credit_note_items', id=cni, credit_note_id=cn, invoice_item_id=U('invoice-item', no, line_no), quantity=1, amount_vnd=amount)
            self.add('credit_note_item_units', credit_note_item_id=cni, order_item_unit_amount_id=uid, amount_vnd=amount)
            self.credit_issue.append((cn, issued))
            self.add('refunds', id=rf, order_id=oid, credit_note_id=cn, status='completed', amount_vnd=amount, approved_by='demo-owner',
                     completed_at=issued + dt.timedelta(minutes=self.r.uniform(10, 240)), idempotency_key='history:refund:' + no)
            self.add('refund_allocations', id=U('refund-part', no), refund_id=rf, payment_receipt_id=receipt_id, order_item_unit_amount_id=uid, amount_vnd=amount)
            self.audit('demo-owner', 'execute_refund', {'orderNo': no}, {'amount': amount}, issued)
            returned.add(uid)
        # reward points once the return window has passed
        for no, oid, customer, delivered, spend, units in self.earn:
            spend -= sum(self.unit_net[u] for u in units if u in returned)
            due = delivered + dt.timedelta(days=14)
            if due > self.cutoff or spend <= 0: continue
            points = spend // 100_000
            customer['spend'] += spend
            if points > 0:
                customer['points'] += points
                self.add('loyalty_entries', id=U('earn', no), user_id=customer['id'], delta=points, kind='earn', order_id=oid, unit_id=None, event_key='history:earn:' + no, created_at=due)
        for c in self.customers:
            self.add('loyalty_accounts', user_id=c['id'], balance_points=c['points'], net_spend_vnd=c['spend'])

    def run(self):
        self.status_updates, self.invoice_issue, self.credit_issue, self.returns, self.earn = [], [], [], [], []
        self.care_plans, self.used, self.returned, self.audits = set(), set(), set(), 0
        self.campaigns()
        rates = self.daily_rates()
        placed, d = [], OPENING
        while d.date() <= self.cutoff.date():
            for kind in ('phone', 'other'):
                lam = rates[(d.date(), kind)] * math.exp(self.r.gauss(0, .22))
                for _ in range(self.poisson(lam)):
                    at = self.at_hour(d)
                    if at < self.cutoff: placed.append((at, kind))
            d += dt.timedelta(days=1)
        placed.sort()
        for at, kind in placed:
            self.place(at, kind)
        cols, data = self.rows['order_item_unit_amounts']
        self.unit_net = {row[cols.index('id')]: row[cols.index('net_amount_vnd')] for row in data}
        self.stock()
        self.after_sales()
        for fee in sorted(self.care_plans):
            self.add('warranty_plans', id=U('care-plan', fee), code=f'CARE-{fee}')
            self.add('warranty_plan_versions', id=U('care-plan-version', fee), plan_id=Raw(f"(SELECT id FROM warranty_plans WHERE code='CARE-{fee}')"), version_no=1, term_months=12,
                     fee_vnd=fee, policy_snapshot={'coverage': 'hardware', 'exclusions': ['liquid', 'accidental'], 'resolution': ['repair', 'same_sku_replace', 'original_net_refund']})
        self.add('app_settings', key=MARKER, value={'version': 1, 'from': OPENING.date().isoformat(), 'to': self.cutoff.isoformat(), 'orders': len(placed), 'customers': len(self.customers)})
        self.bulk_update('orders', 'order_status', '', self.status_updates)
        for iid, no, when in self.invoice_issue:
            self.updates.append(('invoices', f"UPDATE invoices SET lifecycle='issued',invoice_no='{no}',issued_at='{when.isoformat()}',issued_by_user_id='demo-warehouse' WHERE id='{iid}';"))
        for cn, when in self.credit_issue:
            self.updates.append(('credit_notes', f"UPDATE credit_notes SET status='issued',issued_at='{when.isoformat()}' WHERE id='{cn}';"))
        return len(placed)

    def poisson(self, lam):
        l, k, p = math.exp(-lam), 0, 1.0
        while True:
            p *= self.r.random()
            if p <= l: return k
            k += 1


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--db', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--cutoff', default=None, help='last moment of history, ISO time; default: start of today (Vietnam)')
    ap.add_argument('--seed', type=int, default=20230101)
    a = ap.parse_args()
    cutoff = dt.datetime.fromisoformat(a.cutoff) if a.cutoff else dt.datetime.now(VN).replace(hour=0, minute=0, second=0, microsecond=0)
    h = History(a.db, cutoff, a.seed)
    n = h.run()
    with open(a.out, 'w', encoding='utf-8', newline='\n') as f:
        f.write(h.sql())
    counts = {t: len(rows) for t, (_, rows) in h.rows.items()}
    print(f'{n} orders, {len(h.customers)} customers, {len(h.returns)} returns -> {a.out}')
    print(', '.join(f'{t} {c}' for t, c in sorted(counts.items())))


if __name__ == '__main__':
    main()
