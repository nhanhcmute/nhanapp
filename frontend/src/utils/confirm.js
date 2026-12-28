// Hộp xác nhận dạng hàm: `if (!(await confirmDialog('Xóa?'))) return;`
// Thay cho window.confirm của trình duyệt để đồng bộ giao diện. Hộp thoại được vẽ bởi <ConfirmHost /> (mount một lần ở App).
let host = null;

export const registerConfirmHost = (fn) => {
  host = fn;
  return () => { if (host === fn) host = null; };
};

export const confirmDialog = (message, options = {}) => {
  if (!host) return Promise.resolve(window.confirm(message)); // chưa mount host thì vẫn hỏi được, không im lặng đồng ý
  return host({ message, ...options });
};
