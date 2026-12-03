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

Belum ada: mixer volume per aplikasi, spatial audio, spectrum analyzer, AutoEQ, plugin,
jalan otomatis saat Windows menyala.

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
