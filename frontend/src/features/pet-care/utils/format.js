// Hiển thị thông tin thú cưng. Dữ liệu trống hiện "Chưa rõ" thay vì 0.

// Số tháng tuổi tính tròn từ ngày sinh (yyyy-MM-dd)
const monthsSince = (birthDate) => {
  const [y, m, d] = birthDate.split('-').map(Number);
  const now = new Date();
  const months = (now.getFullYear() - y) * 12 + (now.getMonth() + 1 - m) - (now.getDate() < d ? 1 : 0);
  return Math.max(0, months);
};

// Tuổi tính bằng tháng (null nếu không biết) - gửi cho server để áp luật an toàn
export const ageInMonths = (pet) => {
  if (pet?.birthDate) return monthsSince(pet.birthDate);
  if (pet?.age == null || pet.age === '' || Number.isNaN(Number(pet.age))) return null;
  return Math.round(Number(pet.age) * 12);
};

// Ưu tiên tính từ ngày sinh; hồ sơ cũ chỉ có số tuổi
export const formatAge = (pet, t) => {
  const years = (n) => t(n === 1 ? 'petCare.yearOne' : 'petCare.years', { n });
  if (pet.birthDate) {
    const months = monthsSince(pet.birthDate);
    if (months < 1) return t('petCare.underOneMonth');
    if (months < 12) return t(months === 1 ? 'petCare.monthOne' : 'petCare.months', { n: months });
    return years(Math.floor(months / 12));
  }
  if (pet.age == null || pet.age === '') return t('petCare.unknown');
  return Number(pet.age) === 0 ? t('petCare.underOneYear') : years(Number(pet.age));
};

export const formatWeight = (weight, t) => (Number(weight) > 0 ? `${weight} kg` : t('petCare.unknown'));

// "Chưa xác định" là giá trị mà hồ sơ cũ lưu khi bỏ trống giống
export const breedInput = (pet, pick) => (pet.breed?.vi === 'Chưa xác định' ? '' : pick(pet.breed) || '');

export const breedName = (pet, pick, t) => breedInput(pet, pick) || t('petCare.unknownBreed');

// Màu nhãn theo tình trạng lịch chăm sóc (server tính, xem PetCareRules.CareStatus)
export const CARE_STATUS_TONE = { overdue: 'red', due: 'amber', ontrack: 'green', nodata: 'blue' };

export const APPOINTMENT_TONE = { pending: 'amber', confirmed: 'blue', completed: 'green', cancelled: 'red', expired: 'red' };
