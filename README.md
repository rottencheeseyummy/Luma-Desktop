![Luma Desktop — Windows 11 x64](media/luma.jpg)

<p align="center">
  <a href="https://github.com/rottencheeseyummy/Luma-Desktop/releases/latest/download/Luma.exe"><img alt="Unduh Luma.exe" src="https://img.shields.io/badge/Unduh-Luma.exe-aba1ff?style=for-the-badge&labelColor=25253c"></a>
  <a href="https://github.com/rottencheeseyummy/Luma-Desktop/releases/latest"><img alt="Rilis terbaru" src="https://img.shields.io/github/v/release/rottencheeseyummy/Luma-Desktop?style=for-the-badge&label=Rilis&color=89e6d6&labelColor=25253c"></a>
</p>

<p align="center">
  <a href="#mulai">Mulai</a> · <a href="#mode-permanen">Mode permanen</a> · <a href="#taskbar-dan-tray">Taskbar</a> · <a href="#luma-files">Luma Files</a> · <a href="#build-dan-verifikasi">Build</a>
</p>

**Luma Desktop** menambahkan taskbar, pencarian, dan pengelola berkas bertab ke Windows 11 tanpa mengganti Explorer. Coba langsung, lalu tekan <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>L</kbd> untuk kembali ke desktop Windows.

| Pencarian dan taskbar | Personalisasi, kontrol cepat, dan baki |
| :---: | :---: |
| [![Menu Luma dengan latar Laguna](media/desktop.jpg)](media/desktop.jpg) | [![Panel Luma dengan latar Senja](media/panels.jpg)](media/panels.jpg) |

## Mulai

[**Unduh Luma.exe untuk Windows 11 x64**](https://github.com/rottencheeseyummy/Luma-Desktop/releases/latest/download/Luma.exe), simpan di folder pilihanmu, lalu klik dua kali. Tidak perlu admin, installer, atau instalasi .NET terpisah. Menjalankannya lagi membuka panel Luma, bukan membuat taskbar kedua.

> **Memperbarui Luma?** Tekan <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>Q</kbd> sebelum mengganti `Luma.exe` di folder yang sama. Jalankan kembali setelah selesai.

1. Klik logo Luma di kiri atau gunakan **Ctrl + Alt + F**. Ketik nama aplikasi atau file, pilih dengan ↑/↓, lalu Enter. Esc mengosongkan pencarian atau menutup panel.
2. Klik ikon roda gigi di taskbar → **Personalisasi**. Pilih **Orbit**, **Laguna**, atau **Senja**. Klik **Jadikan wallpaper Windows** untuk memakai gambar pilihan itu juga saat Luma dijeda atau ditutup. Jika berganti tema, klik tombol itu lagi untuk memperbarui Windows. Jam dan animasi hanya tampil di Luma.
3. Untuk mengaktifkan juga efek bawaan sistem, nyalakan **Efek Windows & File Explorer**. Sakelar tersebut terpisah dari animasi Luma. Pilihan ini diingat saat Mode permanen aktif.
4. Klik folder kuning atau **Ctrl + Alt + E** untuk Luma Files. Jika jendela Explorer biasa sedang aktif, Luma mencoba membuka lokasi folder yang sama. Lokasi virtual seperti Home bukan jalur folder biasa.
5. **Ctrl + Alt + L** menjeda atau melanjutkan lapisan desktop. **Ctrl + Alt + Q** menutup aplikasi. Alternatif: klik kanan bagian kosong taskbar atau ikon Luma di baki sistem.

| Orbit | Laguna | Senja |
| :---: | :---: | :---: |
| [![Orbit](Assets/Orbit-small.jpg)](Assets/Orbit.jpg) | [![Laguna](Assets/Laguna-small.jpg)](Assets/Laguna.jpg) | [![Senja](Assets/Senja-small.jpg)](Assets/Senja.jpg) |

## Mode permanen

1. Letakkan `Luma.exe` di lokasi tetap. Kalau versi lama masih terbuka, tutup dulu dengan **Ctrl + Alt + Q**, lalu jalankan versi 1.1.0 atau lebih baru.
2. Buka **Personalisasi → Mode permanen**. Sakelar ini awalnya mati. Ketika dinyalakan, Luma langsung aktif, menyalakan wallpaper dan membuat pintasan `Luma Desktop.lnk` di folder Startup akun kamu. Setelah login berikutnya, termasuk setelah restart, Luma terbuka otomatis tanpa memunculkan menu. Windows bisa terlihat sebentar selama proses masuk.
3. **Desktop bersih** menutupi ikon desktop Windows di perangkat yang mendukungnya, tanpa menghapus atau memindahkan berkas. Klik dua kali area kosong untuk membuka folder Desktop di Luma Files. Klik kanan untuk menampilkan ikon lagi. Opsi ini bisa dimatikan tanpa membatalkan startup.
4. **Ctrl + Alt + L** membuka tampilan asli sementara. Tekan lagi untuk kembali ke Luma. **Ctrl + Alt + Q** mengakhiri sesi ini saja; startup tetap terdaftar.
5. Untuk kembali ke Windows, matikan **Mode permanen** di Personalisasi atau klik kanan ikon Luma di tray → **Nonaktifkan mode permanen**. Luma menghapus pintasannya, memulihkan efek Windows dan menjeda lapisan desktop saat itu juga. Luma tetap ada di tray sampai kamu keluar. Menjalankannya manual masih bisa, tetapi tidak otomatis saat masuk lagi.

Jika ingin memindahkan EXE, matikan mode ini sebelum pindah lalu aktifkan lagi dari lokasi baru. Jika aplikasinya sudah berpindah atau tidak dapat dibuka, tekan **Win + R**, jalankan `shell:startup` dan singkirkan hanya pintasan `Luma Desktop.lnk` milik Luma. Periksa juga **Pengaturan → Aplikasi → Startup** jika Windows memblokir mulai otomatis.

### Pintasan Mode permanen

Ketika Mode permanen aktif dan tidak dijeda, tombol Win kiri/kanan dan logo taskbar Luma membuka pencarian Luma. Tekan lagi untuk menutup. Tidak ada tombol Start Windows atau tautan Windows Search saat pencarian kosong. Kolom pencarian tidak memerlukan klik tambahan.

| Tombol | Tujuan |
|---|---|
| Win, Win+S, Win+Q, Ctrl+Esc | Pencarian Luma |
| Win+E | Luma Files |
| Win+Tab | Jendela aktif di Luma |
| Win+A / Win+N | Kontrol cepat / Kalender Luma |
| Win+I | Personalisasi Luma |

Win+D, Win+L, Win+Shift+S dan pintasan lain diteruskan ke sistem. Pengalihan hanya aktif saat Luma berjalan di Mode permanen, dan dilepas saat jeda, keluar, atau mode dimatikan. Tidak ada teks ketikan yang disimpan. Untuk membuka antarmuka asli sementara, tekan **Ctrl+Alt+L**. Pengalihan ini tidak menghapus layanan Search, mengubah layar masuk, UAC, atau dialog sistem. Fitur yang dipanggil langsung dari aplikasi lain atau desktop khusus Windows masih dapat menampilkan antarmuka asli.

## Taskbar dan tray

- Taskbar Luma menempati area taskbar asli di monitor utama. Arahkan penunjuk ke ikon jendela untuk pratinjau DWM. Klik untuk berpindah atau meminimalkan, klik tengah untuk meminta jendela ditutup. Saat ruang habis, gunakan tombol `…`.
- Klik kanan aplikasi di **Semua aplikasi** untuk menyematkannya. Maksimal lima sematan khusus, sesuai ruang yang tersedia. Jika tidak ada, Luma menampilkan dua saran aplikasi di samping tombol Files.
- Klik **⌃** untuk melihat ikon aktif di **Tersembunyi** atau **Di taskbar**. Klik ikon untuk membukanya, atau klik kanan → **Utamakan di baki** untuk menaruhnya di depan dalam tab itu. Favorit tidak mengubah urutan di Windows. Daftar diperbarui setiap 5 detik selama panel terbuka.
- **Atur ikon** membuka pengaturan taskbar Windows. Untuk menu asli aplikasi atau ikon yang tidak merespons, klik kanan **⌃** dalam mode biasa. Jika pop-up Windows tidak tersedia, taskbar asli muncul selama 10 detik. Dalam Mode permanen, kedua klik membuka baki Luma.
- Klik bagian jaringan/suara untuk volume, mute, dan pintasan ke halaman pengaturan Windows. Gulir di atasnya untuk mengubah volume. Jam membuka kalender. Dalam Mode permanen, klik kanan juga menuju panel Luma; di mode biasa, klik kanan membuka Win+A atau Win+N. Garis di ujung kanan menampilkan desktop.
- Taskbar langsung mengalah saat aplikasi layar penuh tampil di monitor utama, juga ketika dialog aplikasi itu, Alt+Tab, atau monitor lain sedang aktif. Taskbar kembali saat kamu membuka jendela lain di depannya atau panel Luma. Jika sedang memakai terminal layar penuh, keluar dari layar penuh atau gunakan pintasan Luma. Jika pintasan dipakai program lain, statusnya tampil di Personalisasi.
- Pencarian mencakup katalog aplikasi Windows, folder profil, pintasan terbaru, dan nama file di Desktop, Unduhan, Dokumen, Gambar, Musik, Video. Mulai dua karakter, penelusuran file dibatasi lima tingkat subfolder, 30.000 entri, 36 temuan, atau sekitar 1,3 detik. Bukan indeks seluruh drive.

## Luma Files

Luma Files adalah pengelola file pendamping. Win+E membuka Luma Files dalam Mode permanen aktif dan File Explorer asli di luar mode tersebut. Luma tidak menimpa `explorer.exe`, asosiasi folder, Start Windows, atau dialog buka/simpan program lain.

| Tombol | Tindakan |
|---|---|
| Ctrl+T / Ctrl+Tab / Ctrl+W | Tab baru / berikutnya / tutup |
| Ctrl+L / Ctrl+F | Ketik alamat folder / filter folder sekarang |
| Alt+← / Alt+→ / Alt+↑ | Kembali / maju / folder induk |
| Alt+P | Panel detail dan pratinjau |
| Ctrl+Shift+N / F2 / F5 | Buat folder / ganti nama / muat ulang |
| Ctrl+A / Ctrl+C / Ctrl+X / Ctrl+V | Pilih semua / salin / potong / tempel |
| Delete | Konfirmasi hapus, gunakan Recycle Bin jika tersedia |

Klik judul kolom untuk mengurutkan. Menu `…` menyediakan sematan folder, file tersembunyi, salin alamat dan akses ke Explorer asli. Seret file untuk menyalin. Lebih dari 600 item memakai daftar virtual agar tidak memuat ratusan thumbnail sekaligus.

## Cara kerja dan pemulihan

- Sakelar **Wallpaper Luma** mengatur lapisan di belakang ikon desktop atau di depannya saat Desktop bersih aktif. Hanya tombol **Jadikan wallpaper Windows** yang mengubah latar Windows. Gambar resolusi penuh disimpan di `%LOCALAPPDATA%\LumaDesktop\Wallpapers`. Untuk menggantinya, buka **Pengaturan Windows → Personalisasi → Latar belakang**. Efek langit dijeda ketika area desktop tertutup penuh atau penghemat daya aktif.
- **Efek Windows & File Explorer** awalnya mati. Saat diaktifkan, Luma meminta animasi jendela, menu, daftar dan tooltip melalui `SystemParametersInfoW` tanpa menyimpan setelan animasi ke profil. Luma juga menyesuaikan nilai yang tersedia untuk mode gelap dan transparansi di `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize`. Respons aplikasi mengikuti dukungan Windows dan aplikasi tersebut. Opsi ini tidak mengganti tata letak Explorer asli.
- Saat dijeda atau ditutup normal, Luma memulihkan efek Windows, bukan wallpaper yang kamu terapkan. Jika dihentikan paksa ketika efek Windows aktif, jalankan Luma lagi untuk memulihkan warna dari `%LOCALAPPDATA%\LumaDesktop\restore-colors.json`. Jika efek animasi sesi masih aktif, keluar dari akun Windows lalu masuk lagi.
- Preferensi lokal berada di `%LOCALAPPDATA%\LumaDesktop\preferences.json`. Kesalahan yang tercatat berada di `luma.log` pada folder yang sama.

## Build dan verifikasi

Di Windows 11 x64 dengan .NET 10 SDK, tutup Luma sebelum membangun ulang, lalu jalankan dari direktori proyek:

```powershell
.\build.cmd
```

Skrip menjalankan publish single-file dan pengujian `--check`. Hasilnya `dist\Luma.exe`, laporan `obj\check\report.txt`, dan render panel di `obj\check\`. Pengujian baca/salin/pindah dan sakelar mode permanen memakai contoh di `obj\check\operations\`, bukan folder Startup asli. Uji lapisan ikon memakai jendela simulasi di luar layar. Untuk publish saja:

```powershell
dotnet publish Luma.csproj -c Release -r win-x64 --self-contained true -o dist -warnaserror
```

Uji integrasi opsional, saat Luma tidak berjalan: `Start-Process .\dist\Luma.exe -ArgumentList '--check-live' -Wait`. Ini menampilkan lapisan sebentar, mengecek posisi taskbar, wallpaper, pintasan dan mode jeda, lalu keluar. Laporan: `obj\check\live.txt`. Uji ini tidak mengaktifkan opsi efek Windows.

Gambar sumber sudah dibundel di `Assets`. `tools\art.py` (Python, Pillow, NumPy) membuat ulang ilustrasi dan ikon. `tools\preview.py` (Pillow) menyusun pratinjau dari hasil dua uji di atas, bukan dari tangkapan layar desktop. Python tidak diperlukan untuk membangun atau menjalankan Luma.
