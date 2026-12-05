# DM-EZ / KZR Dynomas — Project Task List

> **Rujukan UI:**
> - UI Semasa: WPF Dashboard (`DynoDashboard.xaml`)
> - Mockup Sasaran: KZR Proposed Design (`Dynomas mockup ui.png`)

---

## 🎯 Status Keseluruhan
- [x] Kerangka asas WPF Dashboard (`DynoDashboard.xaml`) siap dibina.
- [x] Integrasi dual gauge (RPM & Torque/Speed) dengan digital readout.
- [x] Live Power & Torque curve plotting atas graf tengah.
- [x] Fix curve redraw semasa window resize.
- [ ] Penyelarasan visual & fungsi mengikut cadangan mockup KZR (lihat pecahan task di bawah).

---

## 📋 Task List Mengikut Keutamaan

### Fasa 1: Penyelarasan Gauge Kanan & Kiri (High Priority)
- [x] **Gauge Kanan: Pilihan Mod Speed (KM/H) vs Torque (NM)**
  - Mockup KZR menunjukkan gauge kanan sebagai **`SPEED - KM/H -`** (skala 0 - 240, needle kuning, digital display).
  - UI semasa memaparkan **`TOTAL TORK NM`** (-20 ke +20).
  - *Tindakan:* Tambah keupayaan toggle/binding supaya gauge kanan boleh bertukar antara `Speed (KM/H)` dan `Total Torque (NM)` mengikut mode dyno.
  - *Selesai:* Menu gauge kanan kini ada seksyen `QUICK MODE` (SPEED KM/H = CH15, TOTAL TORQUE NM = CH5). Pilihan disimpan dalam config (`Dial2Channel`). API: `SetRightGaugeChannel(ch)` / `ToggleRightGaugeMode()` dalam `DynoDashboard.xaml.vb`.
- [ ] **Gauge Kiri: Label & Range Engine RPM vs Dyno RPM**
  - Mockup menunjukkan label **`ENGINE -RPM-`** (skala 0 - 16k).
  - Pastikan binding needle & digital text bertukar label secara dinamik bila user klik butang `RPM:ENG` vs `RPM:DYNO` kat panel kiri bawah.

---

### Fasa 2: Banner Branding Bengkel ("YOUR NAME HERE")
- [ ] **Komponen Banner Nama Bengkel / Workshop**
  - Dalam mockup KZR, terdapat banner teks besar di bawah graf: **`YOUR NAME HERE`** (warna cyan/glow).
  - *Tindakan:* Sediakan slot teks banner yang boleh diubah suai melalui menu `SETTING` (contoh: simpan nama bengkel dalam config).
- [ ] **Repositioning Status Komunikasi Controller**
  - Mesej status sambungan (*"NO Coms with Controller..."*) perlu diletakkan pada lokasi yang kemas (contoh: status bar kecil / border bawah) supaya tidak bertindih dengan banner nama bengkel.

---

### Fasa 3: Dynamic Load Control Panel (Bawah Tengah)
- [ ] **Input Dinamik mengikut Mod Beban (Load Mode)**
  - Semasa mod **MANUAL**: Paparkan `LOAD % [-] [ value ] [+] [BRAKE]`.
  - Semasa mod **SPEED / RPM HOLD**: Paparkan `TARGET RPM [-] [ 7000 ] [+]` seperti dalam mockup KZR.
  - Sediakan binding input untuk mod **ACCELERATION** dan **2-POINT**.

---

### Fasa 4: Kemasan Action Buttons & Top Bar
- [ ] **Status Butang Online / Offline (Top Right)**
  - Selaraskan visual badge status sambungan: `ON-LINE` (glow hijau/cyan) vs `OFFLINE` (glow merah) seperti mockup.
- [ ] **Penyelarasan Label Butang Kanan Bawah**
  - Semak padanan fungsi label: `RUN PULL` vs `RUN FILE`.
  - Pastikan penunjuk fail aktif (`C:\Dynomas\SampleDynoRun.CSV`) memaparkan path dengan font/warna yang kontras dan kemas.

---

### Fasa 5: Performance, Testing & Clean Up
- [ ] **Live RPM Axis Max Binding (`WpfLiveRpmAxisMax`)**
  - Pastikan paksi X graf mengikut skala maksimum RPM dyno/enjin secara dinamik semasa dyno run.
- [ ] **Ujian Skrin Penuh (Full Screen Mode) & Scalability**
  - Uji paparan resolusi 1920x1080 (seperti saiz mockup 1080p) untuk memastikan tiada clipping pada elemen sensor bar dan gauge ring.
- [ ] **Kemaskini Dokumentasi & `.claudeignore` Validation**
  - Pastikan fail build/cache tidak mengganggu context AI agent semasa sesi seterusnya.

---

## 💡 Arahan untuk Claude Code / Agent Sesi Baru
> Apabila memulakan sesi baru:
> 1. Baca `TODO.md` dan ambil **SATU** task yang masih belum bertanda `[x]`.
> 2. Laksanakan perubahan kod pada fail berkaitan (`DynoDashboard.xaml`, `UniDyn.vb`, dll.).
> 3. Selepas selesai dan diuji, tandakan task sebagai `[x]` dalam `TODO.md`.
> 4. Jalankan `/compact` atau buka sesi baru untuk task seterusnya bagi menjimatkan token.
