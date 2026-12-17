# Byte Bar

Taskbar baru untuk Windows 10 dan 11 (64-bit), satu keluarga dengan Byte. Byte ada di atas layar, Byte Bar di bawah, jadi keduanya tidak saling menutupi.

![Pratinjau Byte Bar](docs/pratinjau.png)

## Isinya

- Bar hitam pekat bergaya Mengambang atau Penuh, dengan pelat nama aplikasi aktif yang meluncur saat pindah aplikasi.
- Start dengan pencarian, kalkulator, halaman Pengaturan Windows, baris "Sering dipakai", dan pintasan Ctrl + Alt + Spasi.
- Pusat cepat: kontrol musik yang sedang diputar, Wi-Fi, Bluetooth, mode gelap, volume, kecerahan, baterai.
- Pratinjau jendela yang tetap terbuka selama kursor di ikon atau pratinjau, seret untuk mengatur urutan, kalender bahasa Indonesia.
- Seret file ke ikon untuk membukanya dengan aplikasi itu, dan seret `.exe` atau pintasan ke bar untuk menyematkannya.
- Ikon tray aplikasi lain (Discord, OneDrive, antivirus) langsung di bar, dengan panel panah untuk ikon yang tersembunyi.
- Garis kuning di bawah ikon aplikasi yang minta perhatian.
- Lagu di bar: sampul, judul, dan equalizer lagu yang sedang diputar. Arahkan kursor dan judulnya berganti jadi tombol putar, tanpa membuat bar bergeser.
- Saku: seret file ke bar untuk menitipkannya, lalu seret keluar di tempat lain. Cocok untuk memindahkan file antar jendela tanpa menata ulang layar.
- Fokus: hitung mundur 15, 25, atau 50 menit langsung di jam bar, dengan tanda dari aplikasi lain ditahan sampai selesai.
- Taskbar Windows disembunyikan selama Byte Bar berjalan dan dikembalikan saat Byte Bar ditutup atau mati.

Petunjuk lengkap ada di [docs/PETUNJUK.md](docs/PETUNJUK.md).

## Membangun dari kode

Butuh .NET 8 SDK.

```
cd src/ByteBar
dotnet publish -c Release -f net8.0-windows10.0.19041.0 -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

Hasilnya `publish/ByteBar.exe`. Target `net8.0` memakai data contoh dan bisa dijalankan di luar Windows untuk mencoba tampilan. `src/ByteBar.Preview` membuat gambar pratinjau tanpa layar.

## Status

Versi 1.7.0. Bagian yang bicara langsung ke Windows (menyembunyikan taskbar, daftar jendela, ikon asli, volume, kontrol musik, seret file dari Explorer, ikon tray, Saku, lagu di bar) sudah dikompilasi tapi belum diuji di Windows asli.
