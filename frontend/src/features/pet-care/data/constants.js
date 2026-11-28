// Hằng số giao diện của module Thú y thông minh.
// Dữ liệu (thú cưng, bác sĩ, cẩm nang...) nằm trong MongoDB, lấy qua ../api/petCareApi.

export const SPECIES = {
  dog: { emoji: '🐶', bg: '#fff3dc' },
  cat: { emoji: '🐱', bg: '#f5edff' },
  other: { emoji: '🐰', bg: '#e9f6ff' },
};

export const timeSlots = ['08:00', '09:00', '10:00', '11:00', '14:00', '15:00', '16:00', '17:00'];

// Mã nhóm triệu chứng / khoảng thời gian, nhãn nằm trong petCare.chat.symptoms / durations
export const symptomGroups = ['eating', 'digestion', 'skin', 'breathing', 'movement', 'other'];

export const durations = ['lt24h', 'd1to3', 'd4to7', 'gt1w'];

// Chỉ cho đặt lịch trong khoảng này (khớp PetCareRules.MaxBookingDays ở backend)
export const MAX_BOOKING_DAYS = 90;

// Phòng khám dùng giờ Việt Nam (UTC+7), không phụ thuộc múi giờ máy người dùng
const vietnamIso = (offsetDays = 0) => new Date(Date.now() + (7 + offsetDays * 24) * 3600000).toISOString();

export const todayIso = () => vietnamIso().slice(0, 10);
export const isoAfterDays = (days) => vietnamIso(days).slice(0, 10);

// Giờ hẹn (yyyy-MM-dd, HH:mm) đã trôi qua chưa
export const hasPassed = (date, time) => `${date}T${time}` <= vietnamIso().slice(0, 16);
