# 🐾 Nhân's Pet Haven

Website bán thú cưng và đồ dùng cho thú cưng, kèm module **Thú y thông minh** (tư vấn AI, hồ sơ sức khỏe, đặt lịch khám) và ứng dụng di động cho shipper.

### 🔗 [Xem website: nhanpet.netlify.app](https://nhanpet.netlify.app/)

## Tính năng

| Nhóm | Nội dung |
|---|---|
| 🛍️ Mua sắm | Danh mục và tìm kiếm sản phẩm, chó, mèo; giỏ hàng; đặt hàng COD hoặc thanh toán MoMo (môi trường test); theo dõi đơn; thông báo |
| 🩺 Thú y thông minh | Chatbot sàng lọc triệu chứng (Groq AI) có cảnh báo cấp cứu; hồ sơ thú cưng; sổ tiêm phòng, cân nặng, lịch sử khám; đặt và hủy lịch khám; cẩm nang chăm sóc |
| 🔐 Tài khoản | Đăng ký và quên mật khẩu bằng OTP qua email; đăng nhập JWT; phân quyền admin, khách hàng, shipper |
| 🛠️ Quản trị | Quản lý sản phẩm, đơn hàng, cài đặt cửa hàng, ca tư vấn thú y và các trang thống kê |
| 🚚 Shipper (mobile) | Nhận đơn, giao hàng, báo giao thất bại |
| 🌐 Ngôn ngữ | Tiếng Việt và tiếng Anh |

## Công nghệ

| Thành phần | Công nghệ |
|---|---|
| Web | React 18, React Router 7, Material UI, Chart.js (Create React App) |
| API | ASP.NET Core (.NET 8), JWT Bearer, Swagger |
| Cơ sở dữ liệu | MongoDB; một số trang cũ còn dùng Firebase |
| Mobile | React Native (Expo) |
| Dịch vụ ngoài | Groq, MoMo, Gmail SMTP |
| Kiểm thử | xUnit, Moq (backend); Jest (web) |
| Triển khai | Backend trên Render (Docker), web trên Netlify |

## Cấu trúc thư mục

```
├── backend/          API ASP.NET Core
│   └── ECommerceAI/  Controllers, Services, Repositories, Models, SeedData
├── backend.Tests/    Unit test cho backend
├── frontend/         Website React
│   └── src/          pages, components, features/pet-care, services, i18n
├── shipper-app/      Ứng dụng shipper (Expo)
├── render.yaml       Cấu hình Render
└── netlify.toml      Cấu hình Netlify
```

## Bắt đầu

### Yêu cầu

- [Node.js](https://nodejs.org) 16 trở lên (khuyên dùng 20)
- [.NET SDK](https://dotnet.microsoft.com/download) 8.0 trở lên, kèm .NET 8 runtime
- Một MongoDB (Atlas hoặc cài trên máy)

### 1. Cài thư viện

```bash
git clone https://github.com/nhanhcmute/nhanapp.git
cd nhanapp
npm install
npm run install:frontend
```

### 2. Cấu hình backend

Tạo file `backend/.env` từ file mẫu:

```bash
cp backend/.env.example backend/.env        # macOS, Linux, Git Bash
copy backend\.env.example backend\.env      # Windows
```

| Biến | Bắt buộc | Dùng để |
|---|:---:|---|
| `MONGODB_URI` | ✅ | Kết nối database |
| `Jwt__Secret` | ✅ | Khóa ký token đăng nhập, ít nhất 32 ký tự ngẫu nhiên |
| `EmailSettings__SmtpPassword` | | Gửi OTP khi đăng ký và quên mật khẩu |
| `Groq__ApiKey` | | Chatbot AI ([tạo miễn phí](https://console.groq.com)). Thiếu khóa thì chatbot trả lời bằng câu gợi ý mẫu |
| `Jwt__ExpiresHours` | | Thời hạn đăng nhập, mặc định 8 giờ |
| `MoMo__*` | | Khóa MoMo riêng. Để trống thì dùng bộ khóa test công khai |

Tạo nhanh `Jwt__Secret`:

```bash
openssl rand -base64 48
```

```powershell
[Convert]::ToBase64String((1..48 | % { Get-Random -Max 256 }))
```

> ⚠️ Không commit `backend/.env` và không dán khóa vào mã nguồn, issue hay ảnh chụp màn hình.

### 3. Chạy

```bash
npm start
```

| Địa chỉ | Nội dung |
|---|---|
| <http://localhost:3000> | Website |
| <http://localhost:5000/swagger> | Tài liệu API (chỉ khi chạy ở môi trường Development) |

Chạy riêng từng phần: `npm run start:backend` hoặc `npm run start:frontend`.

Khi khởi động, backend tự nạp bác sĩ, bài cẩm nang và dữ liệu mẫu của Thú y thông minh nếu database chưa có.

### Chỉ chạy giao diện

Không cần khóa nào: tạo `frontend/.env.local` trỏ tới backend đã triển khai rồi chạy `npm run start:frontend`.

```
REACT_APP_API_URL=https://nhanapp-backend.onrender.com
```

> ⚠️ Cách này dùng **dữ liệu thật**. Backend đã triển khai phải cùng phiên bản với mã nguồn web trên máy bạn.

## Tài khoản và phân quyền

Tài khoản mới đăng ký là khách hàng. Muốn cấp quyền khác, sửa trường `role` của tài khoản trong collection `users` rồi đăng nhập lại.

| `role` | Vai trò | Quyền chính |
|:---:|---|---|
| 1 | Admin | Trang quản trị `/admin`, bảng ca tư vấn `/pet-care/vet` |
| 2 | Khách hàng | Giỏ hàng, đơn hàng, hồ sơ thú cưng, lịch khám của mình |
| 3 | Shipper | Ứng dụng shipper |

Khách chưa đăng nhập vẫn xem được sản phẩm, dùng giỏ hàng, hỏi chatbot, đọc cẩm nang và xem dữ liệu mẫu của Thú y thông minh.

## API

Request cần đăng nhập gửi kèm token nhận được từ `POST /user.ctr/login`:

```
Authorization: Bearer <token>
```

| Nhóm | Đường dẫn |
|---|---|
| Tài khoản | `/user.ctr`, `/address.ctr` |
| Danh mục | `/product.ctr`, `/cat.ctr`, `/dog.ctr`, `/settings.ctr` |
| Mua hàng | `/api/cart`, `/api/checkout`, `/api/orders`, `/api/payments`, `/api/notifications` |
| Quản trị và giao hàng | `/api/admin/orders`, `/api/shipper` |
| Thú y thông minh | `/petcare.ctr`, `/vetai.ctr` |

## Ứng dụng shipper

1. Sửa `BASE_URL` trong [shipper-app/src/api/client.js](shipper-app/src/api/client.js) thành địa chỉ IP LAN của máy chạy backend.
2. Chạy:

   ```bash
   cd shipper-app
   npm install
   npm start
   ```
3. Mở bằng Expo Go và đăng nhập bằng tài khoản `role = 3`.

## Kiểm thử

```bash
dotnet test backend.Tests/backend.Tests.csproj
```

```bash
cd frontend
npm test -- --watchAll=false
```

Test backend không cần database. Nếu backend đang chạy và lệnh `dotnet test` báo file bị khóa, hãy tắt backend trước.

Khi thêm API mới, khai báo quyền của nó trong [EndpointAuthorizationTests.cs](backend.Tests/Auth/EndpointAuthorizationTests.cs), nếu không test sẽ báo lỗi.

## Triển khai

- **Backend (Render):** đặt `MONGODB_URI`, `Jwt__Secret`, `EmailSettings__SmtpPassword` và `Groq__ApiKey` trong mục Environment của service. Render tự triển khai khi push lên `master`, nên **thêm biến mới trước rồi mới merge**.
- **Web (Netlify):** cấu hình build nằm trong [netlify.toml](netlify.toml). Đặt `REACT_APP_API_URL` nếu muốn dùng backend khác mặc định.

## Giới hạn hiện tại

- Chưa có refresh token; đổi mật khẩu không thu hồi token đã cấp.
- Chưa giới hạn số lần đăng nhập sai.
- Các trang còn đọc ghi trực tiếp Firebase không được JWT bảo vệ.
- Nội dung cẩm nang chăm sóc chưa được bác sĩ thú y thẩm định.
- Thông tin từ chatbot chỉ để tham khảo, không thay thế khám trực tiếp.
