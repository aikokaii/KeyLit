# KeyLit

Kontrol lampu **RGB empat zona** di keyboard Lenovo LOQ dan Legion. Atur warna tiap zona, sinkronkan cahaya dengan ketukan musik, atau ikuti warna di layar. KeyLit berjalan di Windows 11 x64 dan memproses audio secara lokal.

**[Unduh KeyLit.exe](https://github.com/aikokaii/KeyLit/releases/latest/download/KeyLit.exe)** · [Paket portabel v2.1.0](https://github.com/aikokaii/KeyLit/releases/download/v2.1.0/KeyLit-2.1-Portable.zip) · [Semua rilis](https://github.com/aikokaii/KeyLit/releases) · [Cek kompatibilitas](#kompatibilitas) · [Build dari source](#build-dari-source)

![KeyLit menampilkan efek Swipe dengan empat zona warna, pilihan arah, kecepatan dan kecerahan](docs/preview.png)

## Mulai dalam satu menit

1. Unduh **KeyLit.exe** dan jalankan langsung. Kalau ingin mencoba profil dan animasi contoh, unduh paket portabel lalu ekstrak ZIP terlebih dahulu.
2. Periksa indikator di kanan atas. Saat **Keyboard terdeteksi** berwarna hijau, nama laptop dan ID kontroler muncul di atas gambar keyboard. Membuka aplikasi tanpa argumen hanya menampilkan pratinjau.
3. Pilih **Static**, klik kotak warna **1–4** atau **Semua zona**, lalu klik **Terapkan**. Atur kecerahan dan pilih **Jalankan efek**.
4. Klik **Hentikan** untuk berhenti. Jika pengaturan awal tidak dapat dibaca, KeyLit mengembalikan lampu ke putih redup. Gunakan **Fn + Spasi** untuk memilih profil bawaan laptop.

Gunakan satu aplikasi pengendali RGB pada satu waktu. Untuk mempertahankan animasi sambil menutup tampilan, klik tombol panah di kanan atas. Klik ikon KeyLit di area notifikasi untuk membuka kembali.

## Musik

Pilih **Musik** di panel kanan, lalu pilih sumber audio.

| Sumber | Kapan digunakan |
| --- | --- |
| **Semua audio** | Untuk YouTube, browser, game, pemutar musik, dan suara aplikasi lain di laptop. Jika Windows hanya menyediakan audio dari perangkat keluaran default, KeyLit menampilkan **Output utama**. |
| **Spotify desktop** | Untuk mengikuti aplikasi Spotify yang berjalan di laptop. Gunakan **Semua audio** kalau mendengarkan lewat browser. |
| **Demo 120 BPM** | Untuk mencoba efek dengan ketukan simulasi tanpa memutar suara. |

Pilih **Semua ketukan**, **Bass**, atau **Vokal**, pilih **Denyut**, **Alir**, atau **Spektrum**, lalu klik **Mulai sinkron**. Coba sensitivitas **55%** untuk awal. Turunkan jika lampu terlalu sering menyala. Mode Vokal memperkirakan pola harmonik suara manusia sehingga instrumen dengan pola serupa juga bisa memicunya.

![Demo mode Musik dengan pemicu Vokal dan efek Spektrum](docs/demo.png)

## Warna, efek, dan profil

Klik kotak bernomor sesuai urutan zona dari kiri ke kanan. Geser pemilih warna atau ketik nilai HEX maupun RGB. Saat efek sedang aktif, perubahan bisa langsung terlihat di keyboard. Klik **Batal** untuk memulihkan palet sebelum diedit.

<details>
<summary>Lihat pemilih warna</summary>

![Pemilih warna zona dengan bidang saturasi, kontrol hue, HEX, RGB dan palet cepat](docs/picker.png)

</details>

| Pilihan | Cara kerjanya |
| --- | --- |
| Static, Breath, Smooth | Menahan warna, mengatur terang secara perlahan, atau mengganti warna serentak. |
| Wave, SmoothWave, Swipe | Menggeser spektrum atau palet dari satu sisi keyboard ke sisi lain. |
| Lightning, Disco, Christmas | Menampilkan kilatan singkat atau pergantian warna dengan pola acak dan tematik. |
| AmbientLight | Mengambil warna dari empat bagian layar utama. Coba 12 FPS dahulu. Konten yang dilindungi bisa terlihat hitam. |
| Fade, Ripple | Meredupkan lampu saat tidak ada aktivitas atau membuat riak saat ada input. Di luar jendela KeyLit, riak dimulai dari tengah dan klik juga dapat memicu efek. |
| Suhu GPU | Mengubah warna dari hijau ke merah sesuai suhu GPU NVIDIA. Memerlukan driver dengan NVML. |
| Kustom | Memutar rangkaian warna dari JSON dengan durasi dan transisi sendiri. |

**Simpan pengaturan** lewat **Profil → Simpan profil**. Untuk memulihkannya, pilih nama profil dan klik **Gunakan**. Dua contoh tersedia di paket portabel dan folder `src`.

- [Borealis.json](src/Borealis.json) adalah profil Swipe. Buka lewat **Profil → Impor JSON**.
- [Pendar Senja.json](src/Pendar%20Senja.json) adalah animasi empat langkah. Buka lewat **Kustom → Impor JSON**.

Profil dan efek bisa diekspor kembali. KeyLit juga menerima profil empat zona dan langkah efek JSON yang kompatibel dengan format 4JX. Pengaturan khusus KeyLit seperti sinkronisasi musik belum tentu dapat diputar oleh aplikasi lain.

## Kompatibilitas

Target KeyLit 2.1 adalah **Windows 11 x64**, .NET Framework 4.8 atau lebih baru, dan keyboard RGB empat zona dengan salah satu kontroler ITE di bawah ini. Generasi mengikuti [daftar perangkat 4JX](https://github.com/4JX/L5P-Keyboard-RGB#usage). Varian laptop dengan nama sama bisa memakai keyboard yang berbeda.

| Generasi | LOQ | Legion dan Slim | Legion Pro |
| --- | --- | --- | --- |
| 2020 | — | `C955` | `C955` |
| 2021 | — | `C965` | `C965` |
| 2022 | — | `C975` | `C975` |
| 2023 | `C983` | `C984` | `C985` |
| 2024 | `C993` | `C994` | `C995` |

KeyLit memeriksa vendor `048D`, ID produk, HID usage page `FF89`, usage `00CC` dan panjang laporan fitur 33 byte. **LOQ 15IRX9 dengan ID `048D:C993` sudah diuji langsung.** Delapan ID lain telah melewati simulasi deteksi dan masih memerlukan pengujian di laptop fisik. Keyboard putih satu warna, RGB per tombol, serta kontroler di luar daftar belum didukung.

### Jika lampu belum merespons

- **Pratinjau saja** berarti KeyLit belum menemukan tepat satu kontroler yang sesuai. Arahkan kursor ke status untuk melihat alasannya. Hentikan pengendali RGB lain dan klik **Pindai ulang**.
- **Menunggu Spotify** berarti aplikasi desktop belum terdeteksi. Putar musik di laptop atau coba **Semua audio**. Untuk memeriksa lampu tanpa audio, gunakan **Demo 120 BPM**.
- **Sensor GPU NVIDIA tidak tersedia** hanya memengaruhi efek Suhu GPU. Pilih efek lain untuk melanjutkan.

Untuk melaporkan masalah, buka [Issues](https://github.com/aikokaii/KeyLit/issues) dan sertakan model laptop, versi Windows, versi KeyLit, ID kontroler, serta langkah untuk mengulangi masalah. Jangan sertakan nomor seri laptop.

## Teknologi dan privasi

| Komponen | Implementasi |
| --- | --- |
| Antarmuka | C#, .NET Framework, WPF dan XAML. Ikon area notifikasi menggunakan Windows Forms. |
| Kontrol keyboard | Windows SetupAPI dan HID melalui P/Invoke. [Devices.cs](src/Devices.cs) memuat daftar perangkat dan [Lights.cs](src/Lights.cs) mengirim warna empat zona. |
| Musik | [Audio.cs](src/Audio.cs) memakai WASAPI loopback untuk audio aplikasi atau keluaran Windows. [Engine.cs](src/Engine.cs) menganalisis spektrum stereo dengan FFT, dan [Voice.cs](src/Voice.cs) memperkirakan bagian vokal. |
| Animasi | [Motion.cs](src/Motion.cs) mengatur transisi, mengambil sampel warna layar dengan GDI dan membaca suhu lewat NVIDIA NVML jika tersedia. |
| Profil | [Library.cs](src/Library.cs) membaca dan menulis JSON. Sesi dan koleksi disimpan di `%LOCALAPPDATA%\KeyLit`. |

Pemrosesan berlangsung di laptop. KeyLit tidak memakai mikrofon, meminta akun Spotify, atau menyimpan rekaman audio. AmbientLight hanya mengambil sampel warna layar saat efek dijalankan dan tidak menyimpan tangkapan layar. Untuk Fade dan Ripple di latar belakang, aplikasi membaca waktu aktivitas Windows dan perubahan posisi kursor.

## Baris perintah

Jalankan dari folder EXE di PowerShell. Dua perintah ini bisa dijalankan saat aplikasi terbuka dan tidak mengubah lampu.

```powershell
.\KeyLit.exe devices | Out-String
.\KeyLit.exe list | Out-String
```

Perintah `devices` mengembalikan kode 0 ketika kontroler terdeteksi dan 3 ketika hanya pratinjau yang tersedia.

Tutup sesi KeyLit yang aktif sebelum menjalankan efek dari PowerShell. Pilih salah satu perintah berikut. Contoh JSON menggunakan tata letak ZIP portabel.

```powershell
.\KeyLit.exe set -e Wave -d Left -s 3 -b High
.\KeyLit.exe set -e Static -c 30,200,255,46,100,235,170,95,255,251,70,140
.\KeyLit.exe load-profile -p ".\Borealis.json"
.\KeyLit.exe custom-effect -p ".\Pendar Senja.json"
```

Opsi `--hide-window` menyembunyikan jendela di area notifikasi. Opsi `--save` menerima jalur JSON baru.

## Build dari source

Gunakan PowerShell di Windows x64 dengan .NET Framework 4.8, compiler `csc.exe` dalam `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` dan pustaka WPF. Proyek ini tidak memerlukan C++, paket NuGet, atau akun pengembang Spotify.

```powershell
git clone https://github.com/aikokaii/KeyLit.git
Set-Location -LiteralPath .\KeyLit
& .\src\build.ps1
```

Jika mengunduh ZIP source dari GitHub, ekstrak dan jalankan perintah terakhir dari folder yang berisi README ini. Skrip [build.ps1](src/build.ps1) menghasilkan `outputs\KeyLit.exe`. Contoh JSON ada di folder `src`.

Build menjalankan tes deteksi HID, analisis audio, efek, impor JSON dan antarmuka tanpa mengubah lampu. Untuk mengulangi tes dari folder repo setelah build, jalankan perintah berikut.

```powershell
Push-Location -LiteralPath .\src
try {
    .\Check.exe
    .\Check.exe check-hid
} finally {
    Pop-Location
}
```

Tes tambahan `check-hid` memerlukan keyboard yang didukung dan memeriksa akses ke kontroler tanpa mengubah lampu. Argumen `rgb-trial` dan `live` pada program uji akan mengubah lampu fisik.

## Rilis dan referensi

EXE v2.1.0 belum ditandatangani secara digital. Unduh dari [GitHub Releases](https://github.com/aikokaii/KeyLit/releases/tag/v2.1.0). Bandingkan hasil `Get-FileHash .\KeyLit.exe -Algorithm SHA256` dengan berkas [SHA256SUMS.txt](https://github.com/aikokaii/KeyLit/releases/download/v2.1.0/SHA256SUMS.txt) pada rilis yang sama.

Terima kasih kepada [4JX/L5P-Keyboard-RGB](https://github.com/4JX/L5P-Keyboard-RGB) untuk referensi [protokol dan ID kontroler](https://github.com/4JX/L5P-Keyboard-RGB/blob/6e54bd6/driver/src/lib.rs), ide efek, serta [format animasi JSON](https://github.com/4JX/L5P-Keyboard-RGB/blob/6e54bd6/app/src/manager/custom_effect.rs). KeyLit adalah proyek independen dengan implementasi C# untuk Windows.
