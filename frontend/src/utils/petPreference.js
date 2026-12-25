// Nhớ loài thú cưng (Chó/Mèo) của sản phẩm khách vừa xem để gợi ý đúng loài ngay cả khi chưa mua gì.
const KEY = 'petTypeHint';

export const rememberPetType = (petType) => {
  if (petType !== 'Chó' && petType !== 'Mèo') return; // "Cả hai"/rỗng không nói lên loài nào
  try {
    localStorage.setItem(KEY, petType);
  } catch {
    // localStorage bị chặn: bỏ qua
  }
};

export const getPetTypeHint = () => {
  try {
    return localStorage.getItem(KEY) || undefined;
  } catch {
    return undefined;
  }
};
