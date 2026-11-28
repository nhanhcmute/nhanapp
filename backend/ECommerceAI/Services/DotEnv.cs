namespace ECommerceAI.Services
{
    /// <summary>
    /// Đọc file .env (KEY=VALUE mỗi dòng) và đặt thành biến môi trường của tiến trình.
    /// Biến đã có sẵn (vd. đặt trên Render) KHÔNG bị ghi đè. Không có file .env thì bỏ qua.
    /// Dùng "__" trong tên để trỏ tới cấu hình lồng nhau, vd. Groq__ApiKey -> Groq:ApiKey.
    /// </summary>
    public static class DotEnv
    {
        public static void Load()
        {
            var path = FindEnvFile();
            if (path == null) return;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;

                var separator = line.IndexOf('=');
                if (separator <= 0) continue;

                var key = line[..separator].Trim();
                var value = line[(separator + 1)..].Trim();
                if (value.Length >= 2 && (value[0] == '"' || value[0] == '\'') && value[^1] == value[0])
                {
                    value = value[1..^1];
                }

                if (Environment.GetEnvironmentVariable(key) == null)
                {
                    Environment.SetEnvironmentVariable(key, value);
                }
            }
        }

        // Chỉ nhận .env nằm cạnh file .csproj (thư mục backend), để không đọc nhầm .env của frontend ở thư mục gốc.
        // Thứ tự tìm: thư mục đang chạy, ./backend, rồi đi ngược lên từ thư mục chứa dll (bin/Debug/net8.0 -> project).
        private static string? FindEnvFile()
        {
            var cwd = Directory.GetCurrentDirectory();
            var candidates = new List<string> { cwd, Path.Combine(cwd, "backend") };
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null && candidates.Count < 8; dir = dir.Parent)
            {
                candidates.Add(dir.FullName);
            }

            foreach (var dir in candidates)
            {
                var envFile = Path.Combine(dir, ".env");
                if (File.Exists(envFile) && Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.csproj").Any())
                {
                    return envFile;
                }
            }
            return null;
        }
    }
}
