# Melanjutkan pekerjaan EqWin

Branch ini sementara. Isinya rekaman sesi (`rekaman-sesi.md`) dan catatan ini; kode ada di `main`.

## Keadaan per 3 Desember 2026

- `main` berisi EqWin 2.1.0 beserta dokumentasi (commit `c833368`). Tes terakhir: 158/158 lulus.
- **Masalah terbuka:** pengguna sudah mencoba di perangkat lain dan "tidak ada bedanya". Penyebab belum
  diketahui. Belum jelas apakah maksudnya suara atau tampilan.
- Baris konfigurasi EqWin sudah dicocokkan dengan kode sumber Equalizer APO (pemantauan file, `Device:`,
  jenis filter); tidak ditemukan bug di situ. Dugaan: APO tidak memproses perangkat yang dipakai.

## Langkah berikutnya

1. Di perangkat itu, turunkan knob Volume EqWin ke 20%. Bila volume turun, APO bekerja.
2. Bila tidak: cek kartu Status, Device Selector (centang perangkat, restart), lalu Troubleshooting options
   ke SFX/EFX, dan pastikan Audio enhancements di Windows tidak dimatikan.
3. Kumpulkan hasil `KLIK-INI-cek.cmd` (hanya membaca). Skripnya ada di `dist\cek-eqwin.zip` pada PC pembuat;
   folder `dist` tidak ikut ke repo.

## Belum pernah diverifikasi

Installer sampai selesai, efek EQ ke suara, spektrum dari suara asli, Mono/Tukar, dan interaksi mouse atau
keyboard asli pada menu, tray, dan pintasan.

## Cara kerja yang dipakai

- Commit dan push hanya bila pengguna meminta. Identitas commit: `hanafiafan` dengan alamat noreply GitHub.
- Balas dalam bahasa Indonesia.

## Menghapus branch ini

```
git push origin --delete sesi-sementara
```
