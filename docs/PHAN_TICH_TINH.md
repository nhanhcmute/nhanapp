# Kết quả phân tích tĩnh và kiểm thử (số liệu chạy thật)

Chạy ngày 28/12/2026 trên commit `master` hiện tại. Các số dưới đây lấy từ công cụ, không phải ước lượng.

## 1. Kiểm thử và lint

| Hạng mục | Lệnh | Kết quả |
|---|---|---|
| Backend (xUnit) | `dotnet test backend.Tests` | **104 test qua**, 0 lỗi |
| Frontend (Jest) | `npm test -- --watchAll=false` (trong `frontend`) | **35 test qua**, 2 suite |
| Lint frontend (ESLint) | `npm run lint` (trong `frontend`) | **0 lỗi, 83 cảnh báo** (59 `no-unused-vars`, 22 `exhaustive-deps`) |

## 2. Trùng lặp mã (jscpd 3.5.10)

Lệnh: `npx jscpd@3.5.10 backend/ECommerceAI frontend/src shipper-app --config .jscpd.json`
(bỏ `node_modules`, `build`, `public`, file test).

| Ngôn ngữ | File | Dòng | Dòng trùng | Tỉ lệ |
|---|---|---|---|---|
| JavaScript | 148 | 28.870 | 3.187 | **11,04%** |
| C# | 116 | 15.705 | 477 | **3,04%** |
| Tổng | 264 | 44.575 | 3.664 | **8,22%** (205 đoạn clone) |

## 3. SonarQube Community 26.12 (chạy local, project `nhanapp`)

Phạm vi: backend C#, frontend JS, `shipper-app`, `petserver.js`, UI kit; bỏ `node_modules`, `build`, `public`, `bin`, `obj`, `coverage`.

| Chỉ số | Giá trị |
|---|---|
| Dòng code (ncloc) | 42.017 (C# 12.486, JS 28.994) |
| Bug | **120** (rating C) |
| Lỗ hổng bảo mật | **19** (rating E) |
| Security hotspot | 0 |
| Code smell | **168** (maintainability rating A) |
| Trùng lặp | **12,1%** |
| Độ phủ (coverage) | **0,9%** (chỉ đo frontend, chưa đo backend) |
| Quality Gate | Passed (cổng mặc định "Sonar way" chỉ xét code mới nên lần quét đầu luôn qua) |

Phân bổ theo thư mục: frontend 105 bug / 7 lỗ hổng, backend 0 bug / 9 lỗ hổng / 127 smell, shipper-app 10 bug.

Điểm đáng chú ý:
- **105 bug ở frontend phần lớn là một luật** `javascript:S9383` "Promises should not be left unhandled" (110 lần xuất hiện): gọi hàm async mà không `await`/`.catch`.
- **Rating bảo mật E đến từ 1 lỗi BLOCKER** ở `MoMoService.cs:16`: `SecretKey` viết cứng. Giá trị này là khóa **sandbox công khai của MoMo** (`test-payment.momo.vn`), nên là cảnh báo đúng về mặt cấu hình nhưng không lộ khóa thật. Khi lên thật phải đọc từ biến môi trường.
- Lỗ hổng đáng sửa: CORS `AllowAnyOrigin` khi không cấu hình origin (`Program.cs:101`), `Random` thay vì RNG an toàn (`PersonalizationController.cs`, `ImportPetsDataService.cs`), thiếu timeout HTTP ở `GroqVetAiService.cs`, Dockerfile chạy bằng root.
- Độ phủ thấp vì báo cáo coverage C# chưa được nối vào Sonar.

## 4. Chạy lại

```powershell
# jscpd
npx jscpd@3.5.10 backend/ECommerceAI frontend/src shipper-app --config .jscpd.json   # -> reports/jscpd

# SonarQube local
docker run -d --name sonarqube -p 9000:9000 sonarqube:community   # mở http://localhost:9000, tạo token
dotnet tool install --global dotnet-sonarscanner
dotnet sonarscanner begin /k:nhanapp /d:sonar.token=<TOKEN> /d:sonar.host.url=http://localhost:9000 `
  /d:sonar.exclusions="**/node_modules/**,**/build/**,**/public/**,**/bin/**,**/obj/**,**/coverage/**"
dotnet build backend.Tests/backend.Tests.csproj -c Release --no-incremental
dotnet sonarscanner end /d:sonar.token=<TOKEN>
```

## 5. CI công khai

`.github/workflows/ci.yml` chạy trên mỗi push vào `master` và mỗi pull request:
- **backend**: build và `dotnet test`.
- **frontend**: ESLint (lỗi thì fail), Jest, `npm run build`.
- **duplication**: jscpd, đính kèm báo cáo.
- **sonar**: chỉ chạy khi đã cấu hình SonarCloud (biến repo `SONAR_PROJECT_KEY`, `SONAR_ORGANIZATION`, secret `SONAR_TOKEN`).

Ghi chú: `nhanapp.sln` chứa thêm project rỗng `backend/nhanapp` làm hỏng build cả solution, nên CI build thẳng `backend.Tests`.
