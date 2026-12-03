# EqWin

Equalizer suara sistem untuk Windows. Ditulis dari nol, terinspirasi fitur eqMac.
Tidak berafiliasi dengan eqMac/Bitgapp dan tidak memakai kode atau asetnya.
Pengolahan suara dikerjakan oleh [Equalizer APO](https://sourceforge.net/projects/equalizerapo/).

## Pasang dengan installer

Jalankan `bin\EqWinSetup.exe` (butuh admin). Equalizer APO sudah disertakan di dalamnya, tidak perlu internet.
Setelah restart, buka EqWin dari Start Menu dan klik **Hubungkan**. Copot lewat Settings > Apps > EqWin.
Bila membagikan installer ini, sertakan juga `third_party/EqualizerAPO/EqualizerAPO-src-1.4.2.zip` (syarat GPL).

Tampilan mengikuti skala layar Windows (diperkecil bila jendela tidak muat). Bila skala diubah saat
EqWin berjalan, tutup lalu buka lagi.

## Fitur lanjutan (1.2.0)

**Grafik interaktif.** Seret titik untuk mengubah EQ; klik ganda titik untuk reset. Di mode Expert:
seret ke samping untuk mengubah frekuensi, roda mouse di atas titik untuk Q, klik ganda tempat kosong
untuk menambah band, klik kanan titik untuk menghapusnya.

**Impor / ekspor** (tombol menu di kanan atas). Membaca format filter Equalizer APO, termasuk berkas
`ParametricEQ.txt` dari [AutoEq](https://github.com/jaakkopasanen/AutoEq) untuk koreksi headphone.
Format GraphicEQ tidak didukung. Nilai Preamp di berkas diabaikan; gunakan **Cegah clipping**.

**A/B.** Tombol **A** di kanan baris preset menukar dua setelan EQ. Saat pertama ditekan, B dimulai
sebagai salinan A. Volume dan balance tidak ikut ditukar.

**Pintasan keyboard** (bisa dimatikan dari menu): Ctrl+Alt+E aktif/nonaktif,
Ctrl+Alt+PageUp / PageDown volume.

**Jalan saat Windows menyala** (menu): EqWin dimulai tersembunyi di tray.

## Kalau suara tidak berubah (1.3.0)

Kartu **Status** menyebut penyebabnya: APO belum ada, EqWin belum terhubung, APO belum dipasang pada
perangkat yang dipakai (tombol **Pilih perangkat** membuka Device Selector; restart setelahnya), atau
perangkat terpilih tidak tersambung. Menu **Putar suara uji** memutar derau merah muda berulang di
perangkat bawaan Windows, supaya efek EQ mudah didengar. Kecilkan volume dulu.

Versi 1.4.0: ikon tombol, menu, dan dialog gelap; panel perangkat output; tombol Reset EQ kini di
baris preset.

Versi 1.5.0: grafik lebih besar dengan isian gradasi, dan **Warna aksen** (hijau, biru, ungu, oranye)
dari menu.

Versi 2.0.0:

- Tampilan baru: knob bercincin titik, fader logam, pemilih mode bergeser, kartu lebih bulat.
- Berperilaku seperti aplikasi Windows: tombol jendela di kanan, tepi bisa ditarik, bisa dimaksimalkan
  (juga lewat klik ganda bilah judul), dan isi mengikuti ukuran jendela.
- Animasi halus saat ganti mode, preset, dan saklar. Mengikuti pengaturan Windows "Efek animasi".
- **Spektrum suara langsung** di belakang kurva dan meter kiri/kanan di bilah judul. Suara yang sedang
  diputar hanya dibaca untuk digambar: tidak disimpan dan tidak dikirim ke mana pun. Berhenti saat jendela
  disembunyikan, dan bisa dimatikan dari menu. Tidak tampil bila tidak ada perangkat output.

Versi 2.1.0:

- Preset bawaan bertambah menjadi 19 (Basic), 33 (Advanced), dan 16 (Expert), dikelompokkan per kategori.
- **Saluran suara**: Stereo, Mono (berguna bila satu earphone mati atau hanya mendengar di satu telinga),
  atau Tukar kiri/kanan.
- **Urungkan / Ulangi** perubahan EQ: Ctrl+Z dan Ctrl+Y, atau dari menu.
- Ganti preset dari ikon tray, atau dengan Ctrl+Alt+Home / End.

## Pemakaian manual (tanpa installer)

1. Pasang Equalizer APO. Di jendela Configurator, centang perangkat output Anda, lalu restart.
2. Jalankan `bin\EqWin.exe`.
3. Klik **Hubungkan**. `config.txt` APO dicadangkan sebagai `config.txt.sebelum-eqwin`.

Minimize menyembunyikan aplikasi ke tray. Setelah EqWin ditutup, pengaturan EQ **tetap berlaku**;
hilangkan centang **Equalizer aktif** untuk mematikannya.

Pengaturan dan preset: `%APPDATA%\EqWin\settings.json`.

## Fitur

Versi 1.1.0: tampilan baru, ikon aplikasi, indikator status berwarna, petunjuk saat kursor diarahkan,
dan nama preset yang sedang dipakai ditampilkan (diberi tanda **diubah** bila nilainya digeser).

Volume 0–200%, balance, EQ Basic (bass/mid/treble), 10 band, parametric, preset,
pilihan perangkat yang dikenai EQ, grafik respons, pencegah clipping.

Preset bawaan: 11 untuk Basic, 22 untuk Advanced (Flat, Rock, Pop, Jazz, Vocal Booster, dll.),
6 untuk Expert. Simpan preset sendiri dengan tombol **+**; preset bawaan tidak bisa dihapus.

Volume di atas 100% bisa membuat suara pecah. Naikkan perlahan, terutama saat memakai headphone.

Pencegah clipping hanya mengompensasi EQ, bukan penguatan volume di atas 100%.

Belum ada: mixer volume per aplikasi, spatial audio, spectrum analyzer, pencarian profil AutoEq
di dalam aplikasi, plugin.

## Membangun

`build.cmd` atau `build.cmd test` (memakai compiler C# bawaan Windows).

## Copot

Hapus baris `Include: eqwin.txt` dari `config.txt` APO (atau pulihkan cadangannya),
lalu hapus folder ini dan `%APPDATA%\EqWin`.

## Unduh

Installer siap pakai ada di folder `release/` (baca `release/BACA-DULU.txt`).
Kode sumber Equalizer APO ada di `third_party/EqualizerAPO/`.
Untuk membangun installer sendiri, taruh `EqualizerAPO-x64-1.4.2.exe` (SHA-256
`7403be7427bbe1936a40dded082829b6e217fc4f5990fee5cba501f0ae055afa`) di folder yang sama.
