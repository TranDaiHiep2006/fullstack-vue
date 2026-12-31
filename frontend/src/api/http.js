import axios from 'axios'

export const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE || 'http://localhost:5080/api',
})

api.interceptors.request.use((config) => {
  const token = localStorage.getItem('token')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

api.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.status === 401) {
      localStorage.removeItem('token')
      localStorage.removeItem('user')
      if (location.pathname !== '/login') location.href = '/login'
    }
    return Promise.reject(error)
  },
)

export const errMsg = (e) =>
  e?.response?.data?.message ||
  e?.response?.data?.Message ||
  'Không kết nối được máy chủ. Kiểm tra API đang chạy tại cổng 5080.'

export const errCode = (e) => e?.response?.data?.code || e?.response?.data?.Code || ''

export function fmtDate(value) {
  if (!value) return '—'
  return new Date(value).toLocaleDateString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  })
}

export function fmtDateTime(value) {
  if (!value) return '—'
  return new Date(value).toLocaleString('vi-VN', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  })
}

export const fmtMoney = (v) => {
  const n = Number(v)
  return new Intl.NumberFormat('vi-VN').format(Number.isFinite(n) ? n : 0) + 'đ'
}

export const roleLabel = (role) => ({ Student: 'Sinh viên', Librarian: 'Thủ thư', Admin: 'Quản trị' }[role] || role || '—')

export const loanStatusLabel = {
  PendingApproval: 'Chờ duyệt',
  ApprovedWaitingPickup: 'Chờ lấy sách',
  Borrowed: 'Đang mượn',
  Overdue: 'Quá hạn',
  Returned: 'Đã trả',
  Rejected: 'Đã từ chối',
  Cancelled: 'Đã hủy',
  Lost: 'Đã báo mất',
}

export const loanStatusColor = {
  PendingApproval: 'warning',
  ApprovedWaitingPickup: 'info',
  Borrowed: 'primary',
  Overdue: 'error',
  Returned: 'success',
  Rejected: 'error',
  Cancelled: 'grey',
  Lost: 'error',
}

export const fineStatusLabel = {
  Unpaid: 'Chưa đóng',
  Paid: 'Đã đóng',
  Waived: 'Đã miễn',
}

export const fineStatusColor = {
  Unpaid: 'error',
  Paid: 'success',
  Waived: 'grey',
}

export const reservationStatusLabel = {
  Waiting: 'Đang chờ có sách',
  ReadyForPickup: 'Đã có sách — chờ lấy',
  Fulfilled: 'Đã lấy sách',
  Cancelled: 'Đã hủy',
  Expired: 'Đã hết hạn lấy',
}

export const chargeTypeLabel = (t) => ({ Overdue: 'Phạt quá hạn', LostBook: 'Mất sách', DamagedBook: 'Hư hỏng sách' }[t] || 'Phạt quá hạn')
export const chargeTypeColor = (t) => ({ Overdue: 'error', LostBook: 'deep-purple', DamagedBook: 'orange' }[t] || 'error')

export function downloadBlob(data, filename) {
  const url = URL.createObjectURL(data instanceof Blob ? data : new Blob([data]))
  const a = document.createElement('a')
  a.href = url; a.download = filename
  document.body.appendChild(a); a.click(); a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

export const reservationStatusColor = {
  Waiting: 'warning',
  ReadyForPickup: 'info',
  Fulfilled: 'success',
  Cancelled: 'grey',
  Expired: 'error',
}
