<div align="center">

<img src="docs/gambar/advanced.png" alt="EqWin dalam mode Advanced dengan preset Rock dan spektrum suara" width="820">

# EqWin

**Equalizer suara sistem untuk Windows.** Satu installer, antarmuka gelap yang bersih, dan Equalizer APO sebagai mesin suaranya.

![Versi](https://img.shields.io/badge/versi-2.2.1-00cd82)
![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011%20(x64)-0078d4)
![Mesin](https://img.shields.io/badge/mesin-Equalizer%20APO%201.4.2-555)
![Bahasa](https://img.shields.io/badge/UI-Bahasa%20Indonesia-555)

[**⬇ Unduh EqWinSetup.exe**](https://github.com/hanafiafan/eqwin/raw/main/release/EqWinSetup.exe) · [Cara pasang](#cara-pasang) · [Panduan lengkap](docs/PANDUAN.md) · [Riwayat versi](CHANGELOG.md)

</div>

## Fitur

| | |
|---|---|
| **Tiga mode EQ** | Basic (Bass, Mid, Treble), Advanced (10 band, 32 Hz – 16 kHz), Expert (parametric sampai 31 band) |
| **Grafik interaktif** | Seret titik langsung di kurva; di Expert bisa menambah, menggeser, dan menghapus band |
| **69 preset bawaan** | 19 Basic, 34 Advanced, 16 Expert, per kategori; simpan preset sendiri |
| **Spektrum langsung** | Spektrum di belakang kurva dan meter kiri/kanan dari suara yang sedang diputar |
| **Suara** | Volume 0–200%, balance, Stereo / Mono / Tukar kiri-kanan, pencegah clipping otomatis |
| **Perangkat** | Terapkan ke semua perangkat atau satu perangkat; kartu Status menjelaskan bila suara tidak berubah |
| **Alur kerja** | Urungkan/Ulangi, bandingkan A/B, impor AutoEq / Equalizer APO, ekspor EQ |
| **Seperti app Windows** | Bisa diubah ukuran dan dimaksimalkan, ikon tray, pintasan global, jalan saat Windows menyala |
| **Tampilan** | Animasi halus, empat warna aksen, mengikuti skala layar |

<div align="center">
<table>
<tr>
<td><img src="docs/gambar/basic.png" alt="Mode Basic dengan preset Dangdut, aksen biru" width="420"><br><sub>Basic · aksen biru</sub></td>
<td><img src="docs/gambar/expert.png" alt="Mode Expert dengan preset Langkah Kaki, aksen ungu" width="420"><br><sub>Expert · aksen ungu</sub></td>
</tr>
</table>
<sub>Tangkapan layar memakai data contoh.</sub>
</div>

## Kebutuhan

- Windows 10 atau 11, 64-bit (x64)
- Hak administrator saat memasang
- Speaker atau headphone yang sudah terpasang

Tidak perlu internet: Equalizer APO sudah ada di dalam installer (internet hanya dipakai untuk Cari profil AutoEq).

## Cara pasang

1. Pastikan speaker/headphone sudah terpasang dan ada suaranya.
2. Disarankan: buat **System Restore Point**.
3. Unduh [`EqWinSetup.exe`](https://github.com/hanafiafan/eqwin/raw/main/release/EqWinSetup.exe) dan jalankan. Setujui izin admin.
   Installer ini belum bertanda tangan digital, jadi bila SmartScreen muncul pilih **More info → Run anyway**.
4. Di jendela pemilih perangkat Equalizer APO, centang speaker/headphone yang Anda pakai.
5. **Restart** komputer.
6. Buka **EqWin** dari Start Menu, lalu klik **Hubungkan**.

> **Perlu diketahui:** Equalizer APO memasang komponen ke mesin audio Windows dan mematikan proteksi audio
> (`DisableProtectedAudioDG`). Installer menampilkan pemberitahuan ini sebelum melanjutkan.

Cek keaslian unduhan (bandingkan dengan [`release/SHA256SUMS.txt`](release/SHA256SUMS.txt)):

```powershell
Get-FileHash .\EqWinSetup.exe -Algorithm SHA256
```

## Mulai memakai

1. Nyalakan saklar **EQ aktif** di kiri atas.
2. Pilih mode **Basic**, **Advanced**, atau **Expert**.
3. Pilih preset, atau geser knob, fader, dan titik di grafik. Perubahan langsung diterapkan.
4. Simpan setelan Anda dengan tombol penanda **+** di sebelah daftar preset.

| Pintasan | Fungsi |
|---|---|
| `Ctrl+Alt+E` | Aktifkan / matikan equalizer |
| `Ctrl+Alt+PageUp` / `PageDown` | Naikkan / turunkan volume |
| `Ctrl+Alt+Home` / `End` | Preset sebelumnya / berikutnya |
| `Ctrl+Z` / `Ctrl+Y` | Urungkan / ulangi (di jendela EqWin) |

Penjelasan tiap fitur ada di [**Panduan lengkap**](docs/PANDUAN.md).

## Kalau suara tidak berubah

| Status di EqWin | Yang perlu dilakukan |
|---|---|
| Equalizer APO belum ada | Jalankan `EqWinSetup.exe` lagi |
| Belum terhubung | Klik **Hubungkan** |
| APO belum aktif | Klik **Pilih perangkat**, centang perangkat Anda, restart |
| Perangkat tidak tersambung | Sambungkan lagi atau pilih perangkat lain |
| Terhubung, tapi tidak terdengar | Menu → **Putar suara uji** (kecilkan volume dulu); cek perangkat default Windows |

## Mencopot

**Settings → Apps → EqWin**. Equalizer APO dicopot terpisah di tempat yang sama.
Preset Anda tetap ada di `%APPDATA%\EqWin`.

## Privasi

- EqWin tidak punya akun, telemetri, atau pembaruan otomatis. Satu-satunya akses internet adalah **Cari profil AutoEq** di menu, dan hanya saat Anda memakainya: mengunduh daftar profil (disimpan di `%APPDATA%\EqWin`) dan profil yang Anda pilih dari GitHub. Tidak ada data Anda yang dikirim.
- Spektrum membaca suara yang sedang diputar hanya untuk digambar: tidak direkam dan tidak disimpan.
  Berhenti saat jendela disembunyikan, dan bisa dimatikan dari menu.
- Pengaturan tersimpan lokal di `%APPDATA%\EqWin\settings.json`.

## Membangun dari sumber

Cukup compiler C# bawaan Windows (.NET Framework 4); tanpa SDK atau paket tambahan.

```bat
build.cmd           rem bin\EqWin.exe dan bin\EqWinSetup.exe
build.cmd test      rem sekaligus menjalankan tes
```

Untuk membangun installer, taruh `EqualizerAPO-x64-1.4.2.exe` di `third_party\EqualizerAPO\`
(SHA-256 `7403be7427bbe1936a40dded082829b6e217fc4f5990fee5cba501f0ae055afa`).
Tanpa file itu hanya `EqWin.exe` yang dibangun.

```
src/          aplikasi: Core (logika), Controls, Chrome, Motion, Spectrum, App
setup/        installer
tests/        tes logika dan antarmuka
docs/         panduan dan gambar
release/      installer siap pakai
third_party/  kode sumber Equalizer APO (syarat GPL)
```

## Status pengujian

Versi 2.2.1 lulus 170 tes otomatis (logika, konfigurasi, dan antarmuka). Versi 2.2.0 sudah dicoba di satu laptop Windows 11 dengan
perangkat audio: installer sampai selesai, efek EQ pada suara, dan spektrum dari suara asli. **Belum diverifikasi:**
pilihan Tukar kiri-kanan dan beberapa konfigurasi perangkat lain (misalnya Bluetooth selain yang dicoba). Simpan
Restore Point sebelum mencoba.

## Keterbatasan

Belum ada mixer volume per aplikasi, spatial audio, dan plugin.
Impor membaca ParametricEQ penuh; GraphicEQ dicuplik ke 10 band Advanced (detail antar band hilang).

## Kredit dan lisensi

- Pengolahan suara: [**Equalizer APO**](https://sourceforge.net/projects/equalizerapo/) karya Jonas Thedering,
  [GNU GPL v2 atau lebih baru](release/EqualizerAPO-License.txt), disertakan tanpa perubahan.
  Kode sumbernya ada di [`third_party/EqualizerAPO/`](third_party/EqualizerAPO). Sertakan file itu bila
  membagikan installer.
- EqWin ditulis dari nol, terinspirasi fitur eqMac. Tidak berafiliasi dengan eqMac/Bitgapp maupun
  Equalizer APO, dan tidak memakai kode atau aset eqMac.
- Kode EqWin belum diberi lisensi sumber terbuka; hak cipta tetap pada pemilik repositori.
