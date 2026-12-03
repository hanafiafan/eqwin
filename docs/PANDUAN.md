# Panduan EqWin

## Memasang

Jalankan `EqWinSetup.exe` (butuh admin), centang perangkat output Anda di pemilih perangkat Equalizer APO,
restart, lalu buka EqWin dari Start Menu dan klik **Hubungkan**.

### Tanpa installer

1. Pasang Equalizer APO. Di jendela pemilih perangkat, centang perangkat output Anda, lalu restart.
2. Jalankan `EqWin.exe`.
3. Klik **Hubungkan**. `config.txt` milik APO dicadangkan sebagai `config.txt.sebelum-eqwin`.

Bila `config.txt` sudah berisi pengaturan lain, EqWin bertanya apakah pengaturan itu dinonaktifkan atau
dibiarkan (keduanya akan bertumpuk).

## Jendela

- Tarik tepi jendela untuk mengubah ukuran; klik ganda bilah judul untuk memaksimalkan.
- **Minimize** menyembunyikan EqWin ke tray. Klik ganda ikon tray untuk membukanya lagi.
- Setelah EqWin **ditutup**, EQ tetap berlaku. Matikan saklar **EQ aktif** untuk menonaktifkannya.
- Tampilan mengikuti skala layar Windows. Bila skala diubah saat EqWin berjalan, buka ulang aplikasinya.

## Mode EQ

| Mode | Isi |
|---|---|
| Basic | Bass (low shelf 100 Hz), Mid (peak 1 kHz), Treble (high shelf 8 kHz) |
| Advanced | 10 band: 32, 64, 125, 250, 500 Hz, 1, 2, 4, 8, 16 kHz |
| Expert | Sampai 31 band: peak, low shelf, high shelf, low pass, high pass, notch |

## Grafik

- Seret titik untuk mengubah EQ. Klik ganda titik untuk reset.
- Di Expert: seret ke samping untuk frekuensi, roda mouse di atas titik untuk Q, klik ganda tempat kosong
  untuk menambah band, klik kanan titik untuk menghapusnya.
- Batang di belakang kurva adalah spektrum suara yang sedang diputar (bisa dimatikan dari menu).

## Preset

- Preset bawaan dikelompokkan per kategori. Preset buatan Anda muncul di bagian bawah daftar.
- Tombol di baris preset: tempat sampah (hapus preset Anda), penanda + (simpan), panah melingkar
  (reset EQ), dan **A/B**.
- Tanda **(diubah)** berarti nilainya sudah digeser dari preset tersebut.
- Preset juga bisa diganti dari ikon tray, atau dengan Ctrl+Alt+Home / End.

## Urungkan, ulangi, dan A/B

- **Ctrl+Z / Ctrl+Y** (atau dari menu) mengembalikan perubahan nilai EQ, sampai 49 langkah.
  Riwayat hilang saat EqWin ditutup atau saat pindah slot A/B.
- **A/B** menukar dua setelan EQ. Saat pertama ditekan, B dimulai sebagai salinan A.
  Volume, balance, dan saluran tidak ikut ditukar.

## Volume dan saluran

- Volume di atas 100% bisa membuat suara pecah. Naikkan perlahan, terutama saat memakai headphone.
- **Cegah clipping** menurunkan preamp sebesar penguatan EQ. Penguatan volume di atas 100% tidak ikut dipotong.
- **Stereo / Mono / Tukar kiri-kanan** ada di kartu Perangkat output. Mono berguna bila satu earphone mati
  atau Anda hanya mendengar dengan satu telinga.

## Impor dan ekspor

Dari menu di kanan atas. EqWin membaca format filter Equalizer APO, termasuk berkas `ParametricEQ.txt` dari
AutoEq (https://github.com/jaakkopasanen/AutoEq) untuk koreksi headphone. Format GraphicEQ dicuplik ke 10 band mode Advanced, jadi detail di antara band hilang.
Nilai Preamp di berkas diabaikan; gunakan **Cegah clipping**.

## Pintasan keyboard

| Pintasan | Fungsi |
|---|---|
| Ctrl+Alt+E | Aktifkan / matikan equalizer |
| Ctrl+Alt+PageUp / PageDown | Volume |
| Ctrl+Alt+Home / End | Preset sebelumnya / berikutnya |
| Ctrl+Z / Ctrl+Y | Urungkan / ulangi (di jendela EqWin) |

Pintasan Ctrl+Alt bisa dimatikan dari menu.

## Kalau suara tidak berubah

Kartu **Status** menyebut penyebabnya: APO belum ada, EqWin belum terhubung, APO belum dipasang pada
perangkat yang dipakai (tombol **Pilih perangkat**, lalu restart), atau perangkat terpilih tidak tersambung.
Menu **Putar suara uji** memutar derau merah muda berulang di perangkat bawaan Windows, supaya efek EQ mudah
didengar. Kecilkan volume dulu.

## Berkas

| Lokasi | Isi |
|---|---|
| `%APPDATA%\EqWin\settings.json` | Pengaturan dan preset Anda |
| `eqwin.txt` di folder konfigurasi APO | Dibuat otomatis oleh EqWin; jangan diedit |

## Mencopot

Settings > Apps > EqWin. Equalizer APO dicopot terpisah.

Bila dipasang tanpa installer: hapus baris `Include: eqwin.txt` dari `config.txt` APO (atau pulihkan
cadangannya), lalu hapus folder aplikasi dan `%APPDATA%\EqWin`.

## Lisensi

Pengolahan suara oleh Equalizer APO (GNU GPL v2 atau lebih baru), karya Jonas Thedering. EqWin tidak
berafiliasi dengan Equalizer APO maupun eqMac.
