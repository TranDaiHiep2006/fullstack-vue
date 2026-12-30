import axios from 'axios'
export const api = axios.create({ baseURL: import.meta.env.VITE_API_BASE || 'http://localhost:5080/api' })
api.interceptors.request.use(c=>{ const t=localStorage.getItem('token'); if(t) c.headers.Authorization=`Bearer ${t}`; return c })
api.interceptors.response.use(r=>r, e=>{ if(e.response?.status===401){ localStorage.removeItem('token'); if(location.pathname!=='/login') location.href='/login' } return Promise.reject(e) })
export const errMsg = e => e?.response?.data?.message || e?.response?.data?.Message || 'Không kết nối được máy chủ. Kiểm tra API đang chạy tại cổng 5080.'
export const fmtDate = v => v ? new Date(v).toLocaleDateString('vi-VN',{day:'2-digit',month:'2-digit',year:'numeric'}) : '—'
export const fmtMoney = v => new Intl.NumberFormat('vi-VN').format(v||0)+'đ'
