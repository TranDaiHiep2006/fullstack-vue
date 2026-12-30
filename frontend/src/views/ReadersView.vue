<template>
  <div>
    <div class="d-flex align-center justify-space-between flex-wrap ga-3 mb-4">
      <div><h1 class="page-title">Bạn đọc &amp; tài khoản</h1><div class="meta">{{ total }} tài khoản — Thủ thư quản lý sinh viên; Quản trị quản lý cả nhân viên</div></div>
      <v-btn color="primary" prepend-icon="mdi-plus" @click="openCreate">Tạo tài khoản</v-btn>
    </div>
    <v-alert v-if="msg" type="success" variant="tonal" class="mb-4">{{ msg }}</v-alert>
    <v-alert v-if="error" type="error" variant="tonal" class="mb-4">{{ error }}</v-alert>
    <v-alert v-if="tempMsg" type="warning" variant="tonal" class="mb-4" closable @click:close="tempMsg=''">{{ tempMsg }}</v-alert>
    <v-card elevation="0" class="pa-4 mb-4"><v-row dense>
      <v-col cols="12" md="4"><v-text-field v-model="keyword" label="Tìm tên / mã SV / email" prepend-inner-icon="mdi-magnify" clearable @update:model-value="debounced" /></v-col>
      <v-col cols="6" md="2"><v-select v-model="role" :items="roles" label="Vai trò" clearable @update:model-value="()=>{page=1;load()}" /></v-col>
      <v-col cols="6" md="2"><v-select v-model="statusF" :items="statusItems" label="Trạng thái thẻ" clearable @update:model-value="()=>{page=1;load()}" /></v-col>
      <v-col cols="6" md="2"><v-text-field v-model="faculty" label="Khoa" clearable @update:model-value="debounced" /></v-col>
      <v-col cols="6" md="2"><v-text-field v-model="classCode" label="Lớp" clearable @update:model-value="debounced" /></v-col>
    </v-row></v-card>
    <v-skeleton-loader v-if="loading" type="table" />
    <v-card v-else elevation="0">
      <div class="overflow-x-auto"><v-table density="compact">
        <thead><tr><th>Bạn đọc</th><th>Mã / Lớp</th><th>Vai trò</th><th>Thẻ</th><th>Đang mượn</th><th>Phạt chưa đóng</th><th class="text-right">Thao tác</th></tr></thead>
        <tbody>
          <tr v-for="u in items" :key="u.Id">
            <td><div class="font-weight-medium">{{ u.FullName }}</div><div class="meta">{{ u.Email }}</div><div v-if="u.LockReason" class="meta" style="color:#b91c1c">{{ u.LockReason }}</div></td>
            <td><span class="mono">{{ u.Username }}</span><div class="meta">{{ u.ClassCode || '—' }} • {{ u.Faculty || '' }}</div></td>
            <td>{{ roleLabel(u.Role) }}</td>
            <td><v-chip :color="u.IsActive?'success':'error'" variant="tonal" size="small">{{ u.IsActive?'Đang hoạt động':'Đã khóa' }}</v-chip><div class="meta mt-1">Hạn thẻ: {{ fmtDate(u.CardExpiresAt) }}</div></td>
            <td>{{ u.ActiveLoanCount }}</td>
            <td><span :style="{color: u.UnpaidFineTotal>0?'#b91c1c':''}">{{ fmtMoney(u.UnpaidFineTotal) }}</span><div class="meta">{{ u.UnpaidFineCount }} khoản</div></td>
            <td class="text-right text-nowrap">
              <v-btn size="small" variant="text" icon="mdi-eye" title="Chi tiết" @click="openDetail(u)" />
              <v-btn size="small" variant="text" icon="mdi-pencil" title="Sửa hồ sơ" @click="openEdit(u)" />
              <v-btn v-if="u.IsActive" size="small" variant="text" color="error" prepend-icon="mdi-lock-outline" @click="askLock(u)">Khóa thẻ</v-btn>
              <v-btn v-else size="small" variant="text" color="success" prepend-icon="mdi-lock-open-outline" @click="askUnlock(u)">Mở khóa</v-btn>
              <v-btn size="small" variant="text" prepend-icon="mdi-lock-reset" @click="askReset(u)">Đặt lại MK</v-btn>
            </td>
          </tr>
          <tr v-if="!items.length"><td colspan="7" class="text-center py-8 meta">Không có tài khoản nào khớp bộ lọc.</td></tr>
        </tbody>
      </v-table></div>
      <div class="d-flex align-center justify-space-between pa-3"><span class="meta">{{ total }} tài khoản</span><v-pagination v-if="pages>1" v-model="page" :length="pages" density="compact" @update:model-value="load" /></div>
    </v-card>

    <!-- Create / Edit -->
    <v-dialog v-model="formDialog" max-width="640">
      <v-card><v-card-title>{{ form.Id ? 'Sửa hồ sơ bạn đọc' : 'Tạo tài khoản mới' }}</v-card-title>
        <v-card-text>
          <v-alert v-if="formError" type="error" variant="tonal" class="mb-3">{{ formError }}</v-alert>
          <v-row dense>
            <v-col cols="12" md="6" v-if="!form.Id"><v-text-field v-model="form.Username" label="Tên đăng nhập / Mã SV *" class="mono" /></v-col>
            <v-col cols="12" md="6"><v-text-field v-model="form.FullName" label="Họ tên *" /></v-col>
            <v-col cols="12" md="6"><v-text-field v-model="form.Email" label="Email *" /></v-col>
            <v-col cols="12" md="6" v-if="!form.Id"><v-text-field v-model="form.Password" label="Mật khẩu tạm * (≥6 ký tự)" type="text" /></v-col>
            <v-col cols="12" md="6"><v-select v-model="form.Role" :items="createRoles" label="Vai trò" :disabled="!auth.isAdmin" /></v-col>
            <v-col cols="12" md="6" v-if="!auth.isAdmin"><div class="meta">Thủ thư chỉ tạo được tài khoản Sinh viên. Tạo Thủ thư/Quản trị: chỉ Quản trị.</div></v-col>
            <v-col cols="6" md="4"><v-text-field v-model="form.ClassCode" label="Lớp" /></v-col>
            <v-col cols="6" md="4"><v-text-field v-model="form.Faculty" label="Khoa" /></v-col>
            <v-col cols="6" md="4"><v-text-field v-model="form.Phone" label="Điện thoại" /></v-col>
            <v-col cols="6" md="6"><VnDateInput v-model="form.CardIssuedAt" label="Ngày cấp thẻ (dd/MM/yyyy)" /></v-col>
            <v-col cols="6" md="6"><VnDateInput v-model="form.CardExpiresAt" label="Ngày hết hạn thẻ (dd/MM/yyyy)" /></v-col>
            <v-col cols="12" v-if="form.Id"><v-checkbox v-model="form.IsActive" label="Tài khoản đang hoạt động (bỏ chọn = khóa thẻ)" density="compact" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="formDialog=false">Đóng</v-btn><v-btn color="primary" :loading="busy" @click="saveForm">{{ form.Id ? 'Lưu hồ sơ' : 'Tạo tài khoản' }}</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <!-- Lock / Unlock -->
    <v-dialog v-model="lockDialog" max-width="480">
      <v-card><v-card-title>{{ lockUser?.IsActive ? 'Khóa thẻ bạn đọc?' : 'Mở khóa thẻ?' }}</v-card-title>
        <v-card-text><div class="mb-3">{{ lockUser?.FullName }} (<span class="mono">{{ lockUser?.Username }}</span>)</div>
          <v-alert type="info" variant="tonal" class="mb-3">{{ lockUser?.IsActive ? 'Tài khoản bị khóa không đăng nhập/mượn/đặt trước được. Phiếu mượn & phạt vẫn hiển thị; trả sách/đóng phạt vẫn xử lý được.' : 'Mở khóa để bạn đọc đăng nhập trở lại.' }}</v-alert>
          <v-textarea v-model="lockReason" :label="lockUser?.IsActive ? 'Lý do khóa thẻ (bắt buộc)' : 'Ghi chú mở khóa (tùy chọn)'" rows="2" /></v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="lockDialog=false">Đóng</v-btn>
          <v-btn v-if="lockUser?.IsActive" color="error" :disabled="!lockReason.trim()" :loading="busy" @click="confirmLock">Khóa thẻ</v-btn>
          <v-btn v-else color="primary" :loading="busy" @click="confirmUnlock">Mở khóa</v-btn></v-card-actions></v-card>
    </v-dialog>

    <!-- Reset password -->
    <v-dialog v-model="resetDialog" max-width="480">
      <v-card><v-card-title>Đặt lại mật khẩu</v-card-title>
        <v-card-text><div class="mb-3">{{ resetUser?.FullName }} (<span class="mono">{{ resetUser?.Username }}</span>)</div>
          <v-text-field v-model="tempPassword" label="Mật khẩu tạm mới (≥6 ký tự)" /></v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="resetDialog=false">Đóng</v-btn><v-btn color="primary" :disabled="tempPassword.length<6" :loading="busy" @click="confirmReset">Đặt lại mật khẩu</v-btn></v-card-actions></v-card>
    </v-dialog>

    <!-- Detail drawer -->
    <v-navigation-drawer v-model="detailOpen" location="right" temporary width="560">
      <div class="pa-4">
        <div class="d-flex align-center justify-space-between mb-3"><span class="section-title">Chi tiết bạn đọc</span><v-btn icon="mdi-close" variant="text" @click="detailOpen=false" /></div>
        <v-alert v-if="detailError" type="error" variant="tonal" class="mb-3">{{ detailError }}</v-alert>
        <v-skeleton-loader v-if="detailLoading" type="card@2" />
        <template v-else-if="detail">
          <div class="font-weight-bold text-h6">{{ detail.User.FullName }}</div>
          <div class="meta mono">{{ detail.User.Username }} • {{ roleLabel(detail.User.Role) }} • {{ detail.User.ClassCode || '' }} • {{ detail.User.Faculty || '' }}</div>
          <div class="meta mt-1">{{ detail.User.Email }} • {{ detail.User.Phone || '—' }}</div>
          <v-chip :color="detail.User.IsActive?'success':'error'" variant="tonal" size="small" class="mt-2">{{ detail.User.IsActive?'Thẻ đang hoạt động':'Thẻ đã khóa' }}</v-chip>
          <div class="meta mt-1">Cấp thẻ {{ fmtDate(detail.User.CardIssuedAt) }} — Hết hạn {{ fmtDate(detail.User.CardExpiresAt) }}</div>
          <v-row dense class="mt-3">
            <v-col cols="4"><v-card variant="outlined" class="pa-3 text-center"><div class="text-h6">{{ detail.OverdueCount }}</div><div class="meta">Đang quá hạn</div></v-card></v-col>
            <v-col cols="4"><v-card variant="outlined" class="pa-3 text-center"><div class="text-h6">{{ detail.User.ActiveLoanCount }}</div><div class="meta">Phiếu hoạt động</div></v-card></v-col>
            <v-col cols="4"><v-card variant="outlined" class="pa-3 text-center"><div class="text-h6" style="font-size:16px">{{ fmtMoney(detail.User.UnpaidFineTotal) }}</div><div class="meta">Phạt chưa đóng</div></v-card></v-col>
          </v-row>
          <div class="section-title mt-4 mb-2">Đang mượn / chờ lấy ({{ detail.ActiveLoans.length }})</div>
          <div v-for="l in detail.ActiveLoans" :key="'a'+l.Id" class="meta mb-1"><span class="mono">{{ l.LoanCode }}</span> — {{ l.BookTitle }} · {{ loanStatusLabel[l.DisplayStatus] || l.DisplayStatus }} · Hạn {{ fmtDate(l.DueDate) }}</div>
          <div v-if="!detail.ActiveLoans.length" class="meta">Không có.</div>
          <div class="section-title mt-4 mb-2">Chờ duyệt ({{ detail.PendingLoans.length }})</div>
          <div v-for="l in detail.PendingLoans" :key="'p'+l.Id" class="meta mb-1"><span class="mono">{{ l.LoanCode }}</span> — {{ l.BookTitle }} · {{ fmtDate(l.RegistrationDate) }}</div>
          <div v-if="!detail.PendingLoans.length" class="meta">Không có.</div>
          <div class="section-title mt-4 mb-2">Đặt trước ({{ detail.ActiveReservations.length }})</div>
          <div v-for="r in detail.ActiveReservations" :key="'r'+r.Id" class="meta mb-1">{{ r.BookTitle }} · {{ reservationStatusLabel[r.Status] || r.Status }}<span v-if="r.QueuePosition"> · Hàng {{ r.QueuePosition }}/{{ r.QueueLength }}</span></div>
          <div v-if="!detail.ActiveReservations.length" class="meta">Không có.</div>
          <div class="section-title mt-4 mb-2">Phạt gần đây ({{ detail.RecentFines.length }})</div>
          <div v-for="f in detail.RecentFines.slice(0,8)" :key="'f'+f.Id" class="meta mb-1"><span class="mono">{{ f.LoanCode }}</span> — {{ fmtMoney(f.Amount) }} · {{ fineStatusLabel[f.Status] || f.Status }} · {{ fmtDate(f.CreatedAt) }}</div>
          <div v-if="!detail.RecentFines.length" class="meta">Không có.</div>
          <div class="meta mt-3">Tổng phiếu lịch sử: {{ detail.TotalLoans }}</div>
        </template>
      </div>
    </v-navigation-drawer>
  </div>
</template>
<script setup>
import { ref, computed, onMounted } from 'vue'
import { api, errMsg, fmtDate, fmtMoney, roleLabel, loanStatusLabel, fineStatusLabel, reservationStatusLabel } from '../api/http'
import { useAuth } from '../stores/auth'
import VnDateInput from '../components/VnDateInput.vue'
const auth = useAuth()
const items = ref([]); const total = ref(0); const pages = ref(1); const page = ref(1)
const keyword = ref(''); const role = ref(null); const statusF = ref(null); const faculty = ref(''); const classCode = ref('')
const loading = ref(false); const busy = ref(false); const error = ref(''); const msg = ref(''); const tempMsg = ref('')
const roles = [{title:'Sinh viên',value:'Student'},{title:'Thủ thư',value:'Librarian'},{title:'Quản trị',value:'Admin'}]
const statusItems = [{title:'Đang hoạt động',value:'active'},{title:'Đã khóa',value:'locked'}]
const createRoles = computed(() => auth.isAdmin ? roles : roles.filter(r=>r.value==='Student'))
const formDialog = ref(false); const form = ref({}); const formError = ref('')
const lockDialog = ref(false); const lockUser = ref(null); const lockReason = ref('')
const resetDialog = ref(false); const resetUser = ref(null); const tempPassword = ref('')
const detailOpen = ref(false); const detail = ref(null); const detailLoading = ref(false); const detailError = ref('')
let timer; function debounced(){ clearTimeout(timer); page.value=1; timer=setTimeout(load,400) }
async function load(){
  loading.value=true; error.value=''
  try{ const {data}=await api.get('/users',{params:{keyword:keyword.value||undefined,role:role.value||undefined,status:statusF.value||undefined,faculty:faculty.value||undefined,classCode:classCode.value||undefined,page:page.value,pageSize:20}}); items.value=data.Items; total.value=data.TotalCount; pages.value=data.TotalPages }
  catch(e){ error.value=errMsg(e) } finally{ loading.value=false }
}
function openCreate(){ formError.value=''; form.value={Username:'',FullName:'',Email:'',Password:'123456',Role: auth.isAdmin?'Student':'Student',ClassCode:'',Faculty:'',Phone:'',CardIssuedAt:'',CardExpiresAt:'',IsActive:true}; formDialog.value=true }
function openEdit(u){ formError.value=''; form.value={...u, CardIssuedAt: u.CardIssuedAt? u.CardIssuedAt.slice(0,10):'', CardExpiresAt: u.CardExpiresAt? u.CardExpiresAt.slice(0,10):''}; formDialog.value=true }
async function saveForm(){
  busy.value=true; formError.value=''
  try{
    if(form.value.Id){
      await api.put('/users/'+form.value.Id,{FullName:form.value.FullName,Email:form.value.Email,ClassCode:form.value.ClassCode||null,Faculty:form.value.Faculty||null,Phone:form.value.Phone||null,CardIssuedAt:form.value.CardIssuedAt||null,CardExpiresAt:form.value.CardExpiresAt||null,Role:form.value.Role,IsActive:!!form.value.IsActive})
      msg.value='Đã cập nhật hồ sơ.'
    } else {
      const {data}=await api.post('/users',{Username:form.value.Username,FullName:form.value.FullName,Email:form.value.Email,Password:form.value.Password,Role:form.value.Role,ClassCode:form.value.ClassCode||null,Faculty:form.value.Faculty||null,Phone:form.value.Phone||null,CardIssuedAt:form.value.CardIssuedAt||null,CardExpiresAt:form.value.CardExpiresAt||null})
      tempMsg.value=`Tài khoản ${data.User.Username} đã tạo. Mật khẩu tạm (chỉ hiển thị lần này): ${data.TemporaryPassword}`
      msg.value='Đã tạo tài khoản mới.'
    }
    formDialog.value=false; load()
  }catch(e){ formError.value=errMsg(e) } finally{ busy.value=false }
}
function askLock(u){ lockUser.value=u; lockReason.value=''; lockDialog.value=true }
function askUnlock(u){ lockUser.value=u; lockReason.value=''; lockDialog.value=true }
async function confirmLock(){ busy.value=true; try{ await api.post(`/users/${lockUser.value.Id}/lock`,{Reason:lockReason.value.trim()}); msg.value='Đã khóa thẻ.'; lockDialog.value=false; load() }catch(e){ error.value=errMsg(e) }finally{ busy.value=false } }
async function confirmUnlock(){ busy.value=true; try{ await api.post(`/users/${lockUser.value.Id}/unlock`,{Reason:lockReason.value||null}); msg.value='Đã mở khóa thẻ.'; lockDialog.value=false; load() }catch(e){ error.value=errMsg(e) }finally{ busy.value=false } }
function askReset(u){ resetUser.value=u; tempPassword.value='123456'; resetDialog.value=true }
async function confirmReset(){ busy.value=true; try{ const {data}=await api.post(`/users/${resetUser.value.Id}/reset-password`,{TemporaryPassword:tempPassword.value}); tempMsg.value=`Mật khẩu tạm của ${data.username} (chỉ hiển thị lần này): ${data.temporaryPassword}`; resetDialog.value=false }catch(e){ error.value=errMsg(e) }finally{ busy.value=false } }
async function openDetail(u){ detailOpen.value=true; detailLoading.value=true; detailError.value=''; detail.value=null; try{ detail.value=(await api.get('/users/'+u.Id)).data }catch(e){ detailError.value=errMsg(e) }finally{ detailLoading.value=false } }
onMounted(load)
</script>
