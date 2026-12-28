# 🐾 Hướng dẫn chạy dự án Nhân's Pet Haven (cho cả nhóm)

Tài liệu này là hướng dẫn **mới nhất** để chạy dự án trên máy của bạn, gồm cả tính năng **Thú y thông minh** (chatbot AI).
Nếu có chỗ nào khác với `QUICK_START.md` / `SETUP_GUIDE.md` thì **làm theo file này**.

---

## 1. Bạn cần cài sẵn

| Công cụ | Phiên bản | Kiểm tra |
|---|---|---|
| Node.js | 16 trở lên (khuyên dùng 20) | `node --version` |
| .NET SDK | 8.0 | `dotnet --version` |
| Git | bất kỳ | `git --version` |

---

## 2. Chọn cách chạy

| Bạn làm gì? | Cách nên dùng | Cần key không? |
|---|---|---|
| Chỉ sửa **giao diện / frontend** | [Cách A – chỉ chạy frontend](#cách-a--chỉ-chạy-frontend-không-cần-key) | ❌ Không |
| Sửa **backend** hoặc cần dữ liệu riêng để test | [Cách B – chạy cả frontend + backend](#cách-b--chạy-cả-frontend--backend-cần-key) | ✅ Có |

---

## Cách A – Chỉ chạy frontend (không cần key)

Frontend trên máy bạn sẽ gọi thẳng **backend đang chạy trên Render**.

1. Cài thư viện (chỉ cần lần đầu, hoặc khi `package.json` thay đổi):
   ```bash
   npm run install:frontend
   ```
2. Tạo file **`frontend/.env.local`** với nội dung:
   ```
   REACT_APP_API_URL=https://nhanapp-backend.onrender.com
   ```
   > File này đã nằm trong `.gitignore`, không bị đẩy lên git.
3. Chạy:
   ```bash
   npm run start:frontend
   ```
4. Mở <http://localhost:3000>.

> ⚠️ **Cách A dùng dữ liệu THẬT trên production.** Thêm / sửa / xóa sản phẩm, đơn hàng khi test sẽ ảnh hưởng website thật. Muốn test thoải mái thì dùng Cách B.
>
> 💤 Render gói Free sẽ "ngủ" khi không ai dùng – lần đầu mở trang có thể chờ ~50 giây.

---

## Cách B – Chạy cả frontend + backend (cần key)

### Bước 1: Cài thư viện (lần đầu)

```bash
npm install                 # cài công cụ chạy song song ở thư mục gốc
npm run install:frontend    # cài thư viện cho frontend
```

### Bước 2: Tạo file `backend/.env`

Tất cả **mật khẩu và key** của backend nằm trong file `backend/.env`. File này **không có trên git** (để không lộ bí mật), nên mỗi người phải tự tạo:

```bash
# Windows (PowerShell)
copy backend\.env.example backend\.env

# macOS / Linux / Git Bash
cp backend/.env.example backend/.env
```

Mở `backend/.env` và điền giá trị:

| Biến | Dùng để | Lấy ở đâu |
|---|---|---|
| `MONGODB_URI` | Kết nối database (**bắt buộc** – thiếu là backend không chạy) | Xin **trưởng nhóm** qua **tin nhắn riêng** |
| `EmailSettings__SmtpPassword` | Gửi mã OTP qua email (đăng ký, quên mật khẩu) | Xin **trưởng nhóm** qua **tin nhắn riêng** |
| `Groq__ApiKey` | Chatbot AI của Thú y thông minh | **Tự tạo miễn phí** – xem [Bước 3](#bước-3-tạo-key-groq-miễn-phí-cho-chatbot-ai) |

Ví dụ sau khi điền (giá trị là giả):
```
MONGODB_URI=mongodb+srv://user:matkhau@cluster.mongodb.net/pet_shop?retryWrites=true&w=majority
EmailSettings__SmtpPassword=abcdabcdabcdabcd
Groq__ApiKey=gsk_xxxxxxxxxxxxxxxxxxxxxxxxxxxx
```

> 💡 Hai dấu gạch dưới `__` trong tên biến là bắt buộc (`Groq__ApiKey`, không phải `Groq_ApiKey`).

### Bước 3: Tạo key Groq miễn phí (cho chatbot AI)

Mỗi người **tự tạo key riêng** – miễn phí, không cần thẻ.

1. Vào <https://console.groq.com> và đăng nhập (Google / GitHub đều được).
2. Chọn **API Keys** → **Create API Key** → đặt tên (vd. `pet-haven-ten-ban`).
3. **Copy key ngay** – Groq chỉ hiện key đầy đủ **một lần duy nhất**. Lỡ đóng mất thì tạo key mới.
4. Dán vào dòng `Groq__ApiKey=` trong `backend/.env`.

> Không có key Groq thì website vẫn chạy bình thường – chỉ riêng chatbot sẽ trả lời bằng **câu gợi ý mẫu** thay vì AI thật.

### Bước 4: Chạy

Ở **thư mục gốc** của dự án:

```bash
npm start
```

Lệnh này chạy **cả frontend lẫn backend** cùng lúc. Hoặc chạy riêng từng phần ở 2 terminal:

```bash
npm run start:backend     # backend  -> http://localhost:5000
npm run start:frontend    # frontend -> http://localhost:3000
```

| Địa chỉ | Là gì |
|---|---|
| <http://localhost:3000> | Website |
| <http://localhost:5000/swagger> | Tài liệu & thử API của backend |

> Nhớ **xóa** `frontend/.env.local` (nếu đã tạo ở Cách A) để frontend gọi backend trên máy bạn thay vì Render.

---

## 3. Dùng thử Thú y thông minh

Bấm **✨ Thú y thông minh** trên thanh menu, hoặc mở các trang:

| Trang | Đường dẫn |
|---|---|
| Tổng quan | `/pet-care` |
| Tư vấn thú y AI (chatbot) | `/pet-care/ai-consultation` |
| Hồ sơ thú cưng | `/pet-care/pets` |
| Sổ sức khỏe | `/pet-care/health` |
| Đặt lịch khám | `/pet-care/appointments` |
| Cẩm nang chăm sóc | `/pet-care/articles` |
| Bảng điều khiển bác sĩ (**chỉ tài khoản admin**) | `/pet-care/vet` |

**Kiểm tra chatbot AI đã chạy thật chưa:** vào trang Tư vấn thú y AI, hỏi một câu (vd. *"Bé bỏ ăn từ sáng"*).

- ✅ AI trả lời theo đúng tình huống, có hỏi thêm thông tin → **đã kết nối AI**.
- ⚠️ Câu trả lời bắt đầu bằng *"Trợ lý AI tạm thời không kết nối được, đây là gợi ý cơ bản"* → backend chưa chạy hoặc thiếu/sai `Groq__ApiKey`. Xem [Lỗi thường gặp](#5-lỗi-thường-gặp).

**Những điều nên biết:**
- Các câu có dấu hiệu **cấp cứu** (khó thở, co giật, ngộ độc…) được backend chặn và trả cảnh báo ngay, **không** gửi tới AI.
- Mỗi máy (IP) được hỏi tối đa **30 câu / giờ** để tiết kiệm hạn mức miễn phí.
- Hồ sơ thú cưng, sổ sức khỏe, lịch hẹn hiện **lưu tạm trong trình duyệt** (localStorage), chưa lưu xuống database.

---

## 4. ⚠️ Quy tắc bảo mật (cả nhóm phải tuân thủ)

1. **Không bao giờ commit `backend/.env`** (đã có trong `.gitignore` – đừng xóa dòng đó, đừng dùng `git add -f`).
2. **Không dán key / mật khẩu** vào nhóm chat chung, issue, ảnh chụp màn hình hay file `.md`. Chỉ gửi qua tin nhắn riêng.
3. Không ghi key thẳng vào code (`.cs`, `.js`, `appsettings.json`…). Luôn đọc từ biến môi trường / `.env`.
4. **Lỡ làm lộ key?** Báo trưởng nhóm ngay và **xóa key đó** (Groq: trang API Keys → 🗑). Tạo key mới thay thế.
5. Trước khi commit, xem lại `git status` – nếu thấy `.env` trong danh sách thì **dừng lại**.

---

## 5. Lỗi thường gặp

| Hiện tượng | Nguyên nhân | Cách sửa |
|---|---|---|
| Backend báo `MongoDB connection string not configured` | Chưa có `backend/.env` hoặc thiếu `MONGODB_URI` | Làm lại [Bước 2](#bước-2-tạo-file-backendenv) |
| `dotnet run` báo *file is locked by "nhanapp" (…)* / *being used by another process* | Backend cũ vẫn đang chạy ngầm | Tắt terminal backend cũ (Ctrl+C). Nếu không thấy: `Stop-Process -Id <số PID trong thông báo> -Force` (PowerShell) rồi chạy lại |
| Chatbot luôn trả lời *"Trợ lý AI tạm thời không kết nối được…"* | Backend chưa chạy / chưa khởi động lại sau khi sửa `.env` / thiếu `Groq__ApiKey` | Kiểm tra `backend/.env`, rồi **khởi động lại backend** |
| Chatbot báo *"Bạn đã hỏi khá nhiều trong 1 giờ qua"* | Vượt giới hạn 30 câu/giờ | Chờ một lúc, hoặc khởi động lại backend khi test |
| Trình duyệt báo lỗi **CORS** | Frontend không chạy ở cổng 3000 | Chạy frontend ở <http://localhost:3000> (cổng được backend cho phép) |
| Trang không có dữ liệu, console báo lỗi gọi `localhost:5000` | Đang chạy Cách A nhưng chưa tạo `frontend/.env.local`, hoặc backend local chưa chạy | Xem lại Cách A / Cách B |
| Gửi OTP email thất bại | Thiếu `EmailSettings__SmtpPassword` | Xin trưởng nhóm giá trị này |

---

## 6. Dành cho người deploy (Render)

Backend trên Render (service **petshop**) **không đọc** file `.env` – phải đặt biến trong
**Render → service petshop → Environment → Edit → + Add Environment Variable**:

| Biến | Ghi chú |
|---|---|
| `MONGODB_URI` | Chuỗi kết nối MongoDB production (tên phải đúng `MONGODB_URI`) |
| `EmailSettings__SmtpPassword` | Mật khẩu ứng dụng Gmail |
| `Groq__ApiKey` | Key Groq **riêng cho Render** (không dùng chung key cá nhân) |

Sau khi lưu chọn **Save, rebuild, and deploy**.

> ⚠️ Render **tự deploy mỗi khi push lên `master`**. Khi thêm biến môi trường mới mà code bắt buộc dùng, hãy **đặt biến trên Render trước rồi mới push**, nếu không backend có thể không khởi động được.

---

## 7. (Tham khảo) Thêm chữ cho giao diện song ngữ

Website có nút chuyển **VI | EN**. Khi thêm chữ mới vào giao diện, **đừng viết cứng** tiếng Việt / tiếng Anh trong component:

1. Thêm câu vào **cả hai** ngôn ngữ trong file từ điển của trang, ở `frontend/src/i18n/pages/*.js` (hoặc `frontend/src/i18n/translations/vi.js` + `en.js` cho phần dùng chung).
2. Trong component:
   ```js
   import { useLanguage } from '../i18n/LanguageContext';

   const { t } = useLanguage();
   return <h1>{t('shop.listTitle')}</h1>;
   ```
3. Chuỗi có biến: `t('shop.cart.selectAll', { n: cart.length })` với câu dịch `'Chọn tất cả ({n})'`.
