# Byte Bar 3.2.0

Taskbar baru untuk Windows 10 dan 11 (64-bit), satu keluarga dengan Byte. Byte ada di atas layar dan Byte Bar biasanya di bawah, jadi keduanya tidak saling menutupi. Kalau kamu memindahkan Byte Bar ke atas, keduanya bisa bertumpuk di tengah atas layar.

## Yang baru di 3.2.0

- **Bar di kiri atau kanan layar:** Pengaturan, Tampilan, Posisi sekarang punya Kiri dan Kanan. Ikon berdiri bersusun, jam menampilkan jam dan tanggal, dan Start, kalender, Pusat cepat, serta pratinjau jendela terbuka ke samping ke arah tengah layar. Perbesar ikon ikut tumbuh ke arah tengah. Bisa juga lewat Start: ketik `bar di kiri` atau `bar di kanan`.
- **Atur jendela dari bar:** klik kanan ikon aplikasi yang sedang terbuka untuk **Taruh di kiri layar**, **Taruh di kanan layar**, **Perbesar penuh**, **Kecilkan jendela lain**, atau **Kecilkan semua** jendela aplikasi itu. Letaknya dihitung dari layar tempat jendela itu berada, tanpa celah bingkai.
- **Empat widget baru (jadi 17):**
  - **Pengingat:** empat pengingat berikutnya, yang kurang dari sejam diberi warna aksen, dan tombol **Pasang pengingat** membuka Start dengan `ingatkan` siap diketik.
  - **Fokus:** mulai 15, 25, atau 50 menit, tambah 5 menit, atau berhenti, dengan cincin sisa waktu.
  - **Hitung mundur:** 1, 5, 10, atau 25 menit, bisa dijeda. Saat habis, kartu dan suara pengingat muncul, dan kalau Byte terpasang, hitung mundurnya tampil di pulau Byte.
  - **Stopwatch:** mulai, jeda, putaran, ulang.
- **Sudut bisa diatur:** Bulat, Sedang, atau Kotak untuk bar mengambang dan widget desktop (Pengaturan, Tampilan).
- **Pusat cepat:** ubin **Mode daya** sekarang menunjukkan mode Windows yang aktif (hemat daya, seimbang, atau daya penuh) dan menggantinya tiap diklik. Kalau Windows tidak mengizinkan, ubin membuka pengaturan daya. Di bawah ada baris layar: resolusi, kecepatan segar, dan skala.
- **Pembaruan dari dalam Byte Bar:** saat ada versi baru, Pengaturan, Tentang menampilkan catatan rilisnya dan tombol **Pasang sekarang**. Byte Bar mengunduh zip dari halaman rilis GitHub (dengan bilah kemajuan), mencocokkan sidik SHA-256 yang dicatat GitHub, menukar ByteBar.exe, lalu membuka versi baru. Versi lama disimpan sebentar sebagai ByteBar.old.exe: kalau versi baru berhenti dengan galat di menit pertama, versi lama dipasang dan dibuka lagi sendiri. Pengaturan tidak tersentuh. Tidak ada yang diunduh tanpa kamu menekan tombol itu. Kalau folder Byte Bar tidak bisa ditulis (misalnya di Program Files), Byte Bar memberi tahu dan kamu bisa mengunduh dari halaman rilis seperti biasa. Pembaruan dari dalam aplikasi ini berlaku mulai dari 3.2.0 ke versi sesudahnya.
- **Perbaikan:** di Pengaturan, baris pilihan yang panjang (pintasan Start, suara pengingat) tidak lagi membuat judulnya terjepit jadi satu huruf per baris.

### Yang belum ada

- **Tema terang.** Seluruh tampilan Byte Bar dibangun di atas warna gelap. Tema terang yang rapi perlu menggambar ulang setiap panel.
- **Pusat pemberitahuan Windows dan Jangan ganggu.** Windows hanya membagikan pemberitahuan aplikasi lain ke aplikasi dari Microsoft Store, dan tidak menyediakan cara resmi bagi aplikasi lain untuk menyalakan Jangan ganggu. Ubin Pemberitahuan membuka pengaturannya.
- **Suhu prosesor dan GPU.** Windows hanya memberikannya ke program yang berjalan sebagai administrator, dan Byte Bar sengaja tidak meminta itu.
- **Tema dan tata letak widget berbeda per layar, paket ikon, plugin, dan pencarian AI.** Belum dikerjakan, supaya yang sudah ada tetap ringan dan rapi.

## Yang baru di 3.1.0

- **Bluetooth:** ubin Bluetooth di Pusat cepat sekarang menyalakan dan mematikan Bluetooth langsung, dan menyala biru saat Bluetooth aktif. Klik kanan membuka pengaturan Bluetooth. Kalau komputer tidak punya Bluetooth atau Windows tidak mengizinkan, ubin tetap membuka pengaturannya.
- **Widget Koneksi baru:** jaringan yang tersambung, status internet, dan sakelar Bluetooth.
- **GPU:** pemakaian GPU tampil di widget Sistem dan di Pusat cepat, dibaca dari penghitung kinerja Windows yang juga dipakai Pengelola Tugas. Kalau komputer tidak menyediakannya, barisnya tidak ditampilkan.
- **Folder di bar:** seret folder ke bar untuk menyematkannya. Klik folder itu dan isinya terbuka di atas bar sebagai kisi, yang terbaru di depan. Klik untuk membuka, atau seret file keluar ke jendela lain.
- **Widget Catatan baru:** catatanmu dari Start dan kalender. Centang untuk menyelesaikan, dan **Tulis catatan** membuka Start dengan `catat` siap diketik.
- **Pintasan Start bisa dipilih:** Ctrl + Alt + Spasi, Alt + Spasi, Ctrl + Spasi, atau Win + Alt + Spasi (Pengaturan, Tentang, Pintasan). Kalau pilihanmu sudah dipakai aplikasi lain, Pengaturan memberi tahu.
- **Suara pengingat bisa dipilih:** Lonceng, Ding, Peringatan, atau Pelan, dari suara sistem Windows.
- **Tersambung dengan Byte:** kalau Byte terpasang, waktu Fokus tampil sebagai aktivitas di pulau Byte dengan cincin sisa waktu, pengingat ikut muncul di pulau, dan yang sedang berjalan di Byte (pengatur waktu, unduhan) tampil di Pusat cepat. Bisa juga **Ikuti warna Byte**, supaya aksen dan warna dasar bar berganti bersama gaya pulau. Semuanya lewat file di komputer ini saja, dan Byte Bar tetap jalan penuh tanpa Byte. Pengaturannya di Perilaku, Byte.
- **Perbaikan:** di 3.0, klik di widget (tombol lagu, pintasan, centang) tidak berjalan karena tertelan oleh kode seret. Sekarang sudah jalan.

## Yang baru di 3.0.0

Perombakan besar: bar bisa pindah ke atas layar, ikon membesar seperti dock, widget di desktop, tema, dan profil. Semua fitur lama tetap ada.

### Bar dan dock

- **Posisi bar:** bawah atau atas layar (Pengaturan, Tampilan, Posisi). Windows ikut memesan tempat di tepi yang dipilih, jadi jendela yang dimaksimalkan tidak menutupi bar. Panel, pratinjau, dan sembunyi otomatis ikut arahnya.
- **Perbesar ikon:** ikon aplikasi membesar di bawah kursor seperti dock, lalu kembali pelan saat kursor pergi. Pilih kecil, sedang, atau besar. Ruang untuk ikon yang membesar tembus klik, jadi tidak menghalangi jendela di belakangnya.
- **Kepekatan bar:** 100, 85, 70, atau 55 persen. Makin rendah, desktop makin terlihat di balik bar.
- **Warna dasar:** hitam, malam, grafit, kopi, hutan, atau anggur. Warna ini dipakai bar dan widget.
- Dari Start: `bar di atas`, `perbesar ikon`, `bar transparan`.

### Widget desktop

Buka Pengaturan, Widget, lalu nyalakan yang kamu mau. Ada 11 widget:

- **Jam:** jam besar, tanggal, hari libur, dan pengingat berikutnya hari ini.
- **Kalender:** bulan ini, hari ini ditandai, Minggu dan hari libur merah.
- **Cuaca:** suhu dan keadaan sekarang, suhu tertinggi dan terendah hari ini.
- **Sistem:** prosesor, memori, dan disk, dengan garis riwayat prosesor satu menit.
- **Jaringan:** kecepatan unduh dan unggah yang dihitung langsung dari kartu jaringan, dengan grafik satu menit.
- **Baterai:** isi, sedang diisi atau tidak, dan perkiraan sisa waktu.
- **Penyimpanan:** sisa ruang setiap disk.
- **Lagu:** sampul, judul, dan tombol sebelumnya, putar, berikutnya.
- **Volume:** geser untuk mengatur, klik ikon untuk membisukan, atau putar roda tetikus di atasnya.
- **Waktu nyala:** sudah berapa lama komputer menyala.
- **Pintasan:** aplikasi yang kamu sematkan, satu klik untuk membuka.

Seret widget untuk memindahkannya. Ctrl + roda tetikus mengubah ukurannya. Klik kanan untuk ukuran lain atau menutupnya. Letak dan ukuran diingat. Widget duduk di bawah jendela lain dan tidak muncul di Alt+Tab. Dari Start: `widget jam`, `widget cuaca`, atau `widget` untuk membuka halamannya. Kalau letaknya berantakan, tekan **Rapikan letak widget**.

### Tema dan profil

- **9 tema siap pakai** di Pengaturan, Tampilan: Byte, Dock, Kaca, Minimal, Malam, Kopi, Hutan, Anggur, dan Atas. Setiap tema diberi gambar kecil bar supaya terlihat sebelum dipilih.
- **Simpan tema ke file** dan **pakai tema dari file**, untuk dibagikan ke teman. Isian yang tidak dikenal diganti nilai aman.
- **Profil:** simpan pilihan sekarang dengan nama, misalnya Kerja dan Rumah, lalu pindah kapan saja. Tampilan, widget, dan aplikasi yang disematkan ikut. Catatan, pengingat, dan isi Saku tidak ikut, jadi pindah profil tidak menghapus apa pun.

### Lainnya

- **Pencarian terakhir di Start:** delapan pencarian terakhir tampil di halaman awal Start. Klik untuk mencari lagi, klik kanan untuk menghapus. Pencarian kata sandi tidak pernah diingat, dan semuanya bisa dimatikan di Perilaku.
- **Kecepatan jaringan di Pusat cepat:** kecepatan unduh dan unggah sekarang.
- **Mode portabel:** taruh file kosong bernama `portable.txt` di samping `ByteBar.exe`. Semua pengaturan lalu disimpan di folder `ByteBar data` di sebelahnya, jadi Byte Bar bisa dibawa di flashdisk.
- **theme.json:** Byte Bar menulis warna dan gerak yang sedang dipakai ke `theme.json` di folder datanya, supaya aplikasi lain (misalnya Byte) bisa tampil senada.

## Yang baru di 2.2.0

100 fitur baru, ditambah 586 nama kota baru untuk jam dunia. Ketik **?** di Start untuk mencoba yang utama.

### Start: alat teks

- `rapikan json {...}` merapikan JSON, dan `ringkas json {...}` menjadikannya satu baris. Kalau JSON-nya salah, Byte Bar menyebut barisnya.
- `slug Judul Artikel` jadi `judul-artikel`, cocok untuk alamat web dan nama file.
- Gaya penamaan kode: `snake`, `camel`, `kebab`, dan `pascal`, misalnya `camel nama lengkap` jadi `namaLengkap`.
- `rapikan spasi teks` dan `kalimat TEKS` (huruf besar hanya di awal kalimat).
- `acak urutan a, b, c`, `urutkan pisang, apel, ceri`, `urut terbalik ...`, dan `hapus duplikat a, b, a`.
- `hapus baris kosong teks` dan `hitung baris teks`.
- `inisial Budi Santoso` jadi BS.
- Sandi Morse: `morse sos` dan `dari morse ... --- ...`. Juga `rot13 teks`.
- `ascii A` jadi 65, dan `char 65` jadi A.
- `frasa sandi` membuat sandi dari beberapa kata yang mudah diingat, tidak masuk riwayat salinan.
- `waktu baca teks` memperkirakan lama membacanya.

### Start: angka dan statistik

- `median 5 1 3 2`, `modus 1 2 2 3`, dan `stdev 2 4 4 5` (simpangan baku).
- `bulatkan 3,456 2 desimal`, `pecahan 0,75` jadi 3/4, `akar pangkat 3 27`, dan `kuadrat 12`.
- `faktor 360` jadi 2^3 x 3^2 x 5.
- `ganjil genap 7`.
- `1,5 juta` jadi 1.500.000 lengkap dengan terbilangnya. Penulisan seperti `200rb`, `12 juta`, dan `1,5jt` juga dipahami di alat uang.

### Start: uang

- `cicilan 12 juta 12 bulan 10%` memberi cicilan per bulan, total bayar, dan bunganya. Ini perkiraan, cek ke pemberi pinjaman.
- `bunga 10 juta 5% 3 tahun` untuk tabungan atau investasi dengan bunga yang ditambahkan tiap tahun.
- `zakat 100 juta` menghitung 2,5% zakat mal.
- `tip 10% 200rb`.
- `untung 80000 120000` memberi untung, margin, dan kenaikan dari modal.
- `harga satuan 120rb 12 pcs`.
- `naik 5% dari 8 juta` dan `turun 10% 50000`.

### Start: perjalanan

- `120 km 2 jam` memberi kecepatan rata-rata.
- `150 km 60 km/jam` memberi waktu tempuh.
- `300 km 20 liter` memberi irit bensin dalam km per liter dan liter per 100 km.
- `bensin 300 km 15 km/l 10000` menghitung biaya bensin.

### Start: waktu dan tanggal

- `3 jam lagi` atau `45 menit lagi` memberi jam berapa nanti.
- `berapa lama lagi jam 17`.
- `weton` dan `weton 17 agustus 1945` (hari dan pasaran Jawa, misalnya Jumat Legi).
- `fase bulan` memberi fase bulan malam ini dan perkiraan purnama berikutnya.
- `dari 1 januari sampai 17 agustus` menghitung selisih hari.
- `30 hari dari 1 januari 2027`.
- `minggu ke 10` dan `hari ke 100` memberi tanggalnya.
- `minggu ini`, `akhir bulan`, `kuartal`, dan `progres tahun`.
- `gajian 25` menghitung berapa hari lagi gajian, dan menyesuaikan di bulan yang lebih pendek.
- `5 hari kerja lagi` memberi tanggalnya, tanpa akhir pekan dan libur bertanggal tetap.

### Start: jaringan

- `192.168.1.10/24` memberi rentang alamat, netmask, dan jumlah perangkat yang bisa dipakai.

### Start: ubah pengaturan langsung

Ketik lalu Enter: `sembunyi otomatis`, `jam detik`, `12 jam`, `tampilkan tanggal`, `bahasa inggris` atau `bahasa indonesia`, `gaya penuh` atau `gaya mengambang`, `ikon kecil`, `ikon normal`, `ikon besar`, `tanpa gerak` atau `gerak lembut`, `aksen biru` (juga hijau, kuning, koral, ungu, ikut windows), `kosongkan papan klip`, `hapus riwayat salinan`, `pembersihan disk`, dan `pengaturan byte bar`.

### Pengingat

- **Berkala:** `ingatkan setiap 2 jam minum air` atau `tiap 30 menit peregangan` (paling sering tiap 5 menit).
- **Tiap akhir pekan:** `ingatkan tiap akhir pekan jam 8 olahraga`.
- **Tiap tahun:** `ingatkan setiap tahun 17 agustus upacara`.

### Kalender, jam, dan bar

- **Weton dan fase bulan** di keterangan kalender, di tanggal yang diklik, dan di petunjuk jam (Pengaturan > Perilaku > Weton dan fase bulan).
- **Klik dua kali tanggal** di kalender untuk memasang pengingat di hari itu.
- **Format tanggal di bar:** Kam 25 Des, 25/12/2026, atau 25 Des 2026.
- **Klik tengah jam** menyalin jam dan tanggal sekarang. **Klik tengah tombol Start** membuka daftar yang bisa diketik.

### Pusat cepat

- Tiga ubin baru: **Riwayat salin**, **Fokus 25**, dan **Unduhan**.

### Satuan

- Tanah: tumbak (juga ru), bata, bau, dan are. Misalnya `10 tumbak ke m2`.
- Suhu Reamur: `100 °C ke reamur`.
- Irit bensin: `15 km/l ke l/100km`.
- Petabyte, BTU, elektronvolt, dan kgf/cm².

### Jam dunia

- 586 nama kota baru: hampir semua kota di daftar zona waktu dunia, misalnya `jam reykjavik`, ditambah lebih dari 200 kota dan kabupaten di Indonesia, misalnya `jam purwokerto`, `jam samarinda`, atau `jam ternate`.

### Keandalan

- Lebih dari 90 uji otomatis baru untuk semua tambahan ini, dijalankan di Windows oleh GitHub setiap ada perubahan.
- Pemakaian RAM tetap rendah: sekitar 61 MB saat diam dan sekitar 76 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 2.1.0

Lebih dari 100 tambahan baru. Ketik **?** di Start untuk mencoba yang utama.

### Start: alat teks

- `base64 halo` mengubah teks ke base64, dan `dari base64 aGFsbw==` mengembalikannya.
- `url encode teks` dan `url decode teks` untuk alamat web.
- `sha256 teks`, `sha1 teks`, dan `md5 teks` untuk sidik teks.
- `huruf besar teks`, `huruf kecil teks`, `judul teks` (setiap kata diawali huruf besar), dan `balik teks`.
- `lorem` menyalin teks contoh untuk desain.

### Start: angka

- Basis bilangan: `255 ke hex`, `10 ke biner`, `64 ke oktal`, `0xff` atau `0b1010 ke desimal`.
- Angka Romawi: `romawi 2026` jadi MMXXVI, dan `romawi xiv` jadi 14.
- Terbilang: `terbilang 1500000` jadi "satu juta lima ratus ribu", cocok untuk kuitansi. Di tampilan bahasa Inggris hasilnya dalam bahasa Inggris.
- `rata-rata 7 8 9`, `jumlahkan 1,5 2,5`, `max 3 9 4`, dan `min 3 9 4`.
- `97 prima` atau `prima 91` (sekaligus menyebut pembaginya).
- `fpb 12 18` dan `kpk 4 6`.
- `25 dari 80 berapa persen` dan `dari 80 ke 100` (naik atau turun berapa persen).

### Start: uang

- `diskon 30% 250000` memberi harga akhir dan berapa yang dihemat.
- `ppn 11% 100000` memberi harga termasuk pajak.
- `bagi 150000 ke 4 orang` untuk patungan.

### Start: waktu dan tanggal

- `jam 9 sampai 17.30` memberi lamanya, termasuk yang melewati tengah malam seperti `22.00 - 06.00`.
- `15.00 wib ke wit`, juga WITA, UTC, dan GMT.
- `unix 1700000000` mengubah waktu Unix jadi tanggal, dan `unix` saja memberi waktu Unix sekarang.
- `hijriah` untuk tanggal Hijriah hari ini, atau `hijriah 1 januari` untuk tanggal lain. Ini perkiraan, penetapan resmi bisa beda sehari.
- `umur 17 agustus 1995` memberi umur dan ulang tahun berikutnya. `umur 2000` juga bisa.
- `hari kerja sampai 31 desember` menghitung hari kerja tanpa Sabtu, Minggu, dan libur bertanggal tetap.
- `kabisat 2028` dan `berapa hari februari 2028`.
- `zodiak 17 agustus` dan `shio 2024`.

### Start: iseng dan praktis

- `kertas a4` (juga A0 sampai A6, B5, F4, Letter, Legal) memberi ukurannya dalam milimeter dan inci.
- `pin` atau `pin 8` membuat PIN acak yang tidak masuk riwayat salinan.
- `warna acak` dan `pilih nasi, mie, bakso` untuk mengundi.

### Start: atur komputer

- `volume 30`, `bisu`, dan `bunyikan`.
- `kecerahan 70` (di layar yang mengizinkan Windows mengaturnya).
- `mode gelap` dan `mode terang`.
- `tampilkan desktop` dan `tangkap layar`.
- `unduhan`, `dokumen`, `gambar`, `musik`, `video`, dan `folder desktop` langsung membuka foldernya.
- `fokus 40` memulai fokus dengan menit pilihanmu, dan `berhenti fokus` menghentikannya.
- `cuaca` dan `baterai` memberi keadaannya sekarang.
- 23 halaman Pengaturan Windows baru bisa dicari, antara lain Pemberitahuan, Printer, Privasi, Kamera, Mikrofon, VPN, Hotspot, sidik jari dan PIN, Tentang komputer ini, dan Mode game.

### Pengingat

- `ingatkan nanti malam telepon ibu`, juga pagi, siang, dan sore.
- `ingatkan besok pagi lari` dan `ingatkan besok malam nonton`.
- `ingatkan minggu depan bayar asuransi`, `ingatkan bulan depan perpanjang domain`, dan `ingatkan akhir pekan cuci mobil`.
- Ketik `pengingat` di Start untuk melihat semua pengingat. Enter dua kali, atau klik kanan, membatalkan yang dipilih.
- Kartu pengingat kini bisa ditunda **10 menit**, **1 jam**, atau sampai **Besok**.
- Jam untuk pengingat tanpa jam bisa dipilih: 07.00, 08.00, 09.00, atau 10.00 (Pengaturan > Perilaku > Pengingat).
- Bunyi pengingat bisa dimatikan.

### Kalender, jam, dan catatan

- **Tulis catatan langsung di kalender:** kotak baru di bagian Catatan, ketik lalu Enter.
- **Tanggal Hijriah** di bawah tanggal, di keterangan tanggal yang diklik, dan saat kursor diam di atas jam (Pengaturan > Perilaku > Tanggal Hijriah).
- **Minggu dimulai hari Senin** (Pengaturan > Perilaku).
- **Jam 12 jam** dengan AM dan PM di bar dan kalender (Pengaturan > Perilaku).
- **Keyboard di kalender:** panah kiri dan kanan mengganti bulan, atas dan bawah mengganti tahun, Home kembali ke hari ini.
- **Shift + roda mouse** melompat setahun, dan klik nama bulan kembali ke hari ini.
- **Menu klik kanan jam** kini punya Pasang pengingat, Tulis catatan, Salin tanggal hari ini, dan Salin jam sekarang.
- Petunjuk di jam kini juga menyebut jumlah catatan yang menunggu.
- Klik kanan catatan di Start untuk **menyalin semua catatan** sekaligus.
- Start menyapa dengan ucapan hari besar, misalnya "Selamat Hari Natal, Rain" pada 25 Desember.

### Pusat cepat

- Tiga ubin baru: **Mode pesawat**, **Suara**, dan **Pemberitahuan**.

### Satuan dan kota

- Dapur: `2 sdm ke ml`, `1 cup ke sdt`, juga pint, quart, dan fl oz.
- Internet: `100 mbps ke mb/s`, juga kbps, Gbps, dan KB/s. Bit, kbit, Mbit, dan Gbit untuk ukuran data.
- Lainnya: meter kubik, kuintal, stone, mil laut, mikrometer, nanometer, milidetik, bulan, dekade, abad, dan mach.
- 13 kota baru di jam dunia: Bagdad, Kyiv, Warsawa, Wina, Brussel, Dublin, Vancouver, Lima, Bogota, Santiago, Casablanca, Brisbane, dan Adelaide.

### Keandalan

- Lebih dari 110 uji otomatis baru untuk semua tambahan ini, dijalankan di Windows oleh GitHub setiap ada perubahan.
- Pemakaian RAM tetap rendah: sekitar 61 MB saat diam dan sekitar 74 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 2.0.0

Pembaruan besar dengan lebih dari 70 tambahan. Semuanya bisa dicoba dengan mengetik **?** di Start.

### Start: ketik, langsung dapat jawabannya

- **Hitung hari:** `100 hari lagi`, `3 minggu lagi`, `10 hari yang lalu`.
- **Menuju tanggal tertentu:** `berapa hari lagi 17 agustus`, `berapa hari lagi natal`, `berapa hari lagi tahun baru`.
- **Hari apa:** `hari apa 17 agustus 2045` atau `1 mei 2027 hari apa`, sekaligus menyebut kalau tanggal itu hari libur.
- **Tanggal hari ini:** ketik `tanggal` untuk tanggal lengkap, minggu ke berapa, dan hari ke berapa dalam tahun ini.
- **Hari libur terdekat:** ketik `libur`.
- **Warna:** ketik kode seperti `#3d8bfd` atau `rgb(0, 128, 255)` untuk melihat warnanya, kode heksa, dan HSL. Enter menyalin kodenya.
- **Sandi acak yang kuat:** ketik `sandi`, atau `sandi 24` untuk 24 karakter. Enter menyalinnya. Sandi ini tidak masuk riwayat salinan Byte Bar maupun riwayat Win + V, dan papan klip dikosongkan lagi setelah satu menit kalau kamu belum menyalin hal lain.
- **UUID acak:** ketik `uuid`.
- **Angka acak:** `acak 1-100`, atau `acak 6`.
- **Lempar koin** dan **lempar dadu:** ketik `koin` atau `dadu`.
- **Hitung kata:** `hitung kata` lalu teksnya, atau `hitung kata` saja untuk teks yang terakhir kamu salin.
- **Alamat IP:** ketik `ip`.
- **Lama komputer menyala:** ketik `menyala` atau `uptime`.
- **Hitungan tambahan:** `akar 144`, `5!` (faktorial), dan `15% dari 200`.
- **Cari di situs tertentu:** awali dengan `yt` untuk YouTube, `g` untuk Google, `w` untuk Wikipedia, `maps` untuk Google Maps, atau `terjemah` untuk Google Terjemahan. Contoh: `yt lagu santai`.
- **Buka alamat situs langsung:** ketik `github.com` lalu Enter.
- **Buka folder langsung:** ketik `C:\Users`, `%appdata%`, atau `shell:startup`.
- **Perintah komputer:** ketik `kunci`, `tidur`, `mulai ulang`, `matikan`, atau `keluar akun`. Yang bisa menutup aplikasimu (mulai ulang, matikan, keluar akun) minta Enter dua kali supaya tidak terpencet.
- **Cari pengaturan Byte Bar:** ketik misalnya `byte bar`, `tema`, atau `cadangan`, dan halaman Pengaturan yang tepat langsung terbuka.
- **Mesin cari pilihanmu:** pencarian web dari Start bisa memakai Google, Bing, atau DuckDuckGo (Pengaturan > Perilaku > Start dan kalender).
- **Satuan baru:** tekanan (`30 psi ke bar`, atm, kPa, mmHg), energi (`500 kkal ke kj`, kalori, kWh), daya (`100 hp ke kw`, PK, watt), dan sudut (`180 derajat ke rad`).
- **20 kota baru di jam dunia,** antara lain Dili, Doha, Karachi, Dhaka, Kathmandu, Nairobi, Johannesburg, Lisbon, Athena, Zurich, Mexico City, Buenos Aires, dan Honolulu.
- **Klik kanan aplikasi** di Start: **Jalankan sebagai administrator** dan **Buka lokasi file**.
- **Klik kanan file terbaru:** **Buka lokasi file** dan **Salin alamat file**.
- **Klik kanan riwayat salinan:** hapus satu salinan, atau hapus semua riwayat.
- **Klik kanan catatan** di Start untuk menghapusnya.
- **Sapaan menyebut hari libur,** misalnya "besok Hari Raya Natal". Sapaannya bisa dimatikan di Pengaturan > Perilaku.
- **Daftar ? lebih lengkap:** 16 contoh yang bisa langsung dicoba.

### Pengingat yang lebih pintar

- **Tanggal tertentu:** `ingatkan 25 desember jam 9 telepon nenek`, `ingatkan tanggal 28 servis motor`, atau `ingatkan 30/12 jam 14.30 rapat`. Tanpa jam, pengingat berbunyi pukul 09.00.
- **Nama hari:** `ingatkan senin jam 8 kirim laporan`, atau `ingatkan lusa jam 7 pagi berangkat`.
- **Setiap hari:** `ingatkan setiap hari jam 7 minum obat`.
- **Setiap hari kerja:** `ingatkan setiap hari kerja jam 8 absen` (Senin sampai Jumat).
- **Setiap minggu:** `ingatkan tiap senin jam 8 rapat tim`.
- **Setiap bulan:** `ingatkan tiap tanggal 25 bayar kos`.
- **Hitungan minggu:** `ingatkan 2 minggu lagi perpanjang SIM`.
- **Tunda 1 jam:** kartu pengingat kini punya pilihan **1 jam** selain **Tunda 10 menit**.
- Pengingat berulang diberi keterangan seperti "tiap hari" di kalender dan di menu klik kanan jam, dan langsung pindah ke giliran berikutnya setelah berbunyi. Kalau komputer mati lama, giliran yang terlewat tidak menumpuk.

### Kalender

- **Hari libur nasional** yang tanggalnya tetap (1 Januari, 1 Mei, 1 Juni, 17 Agustus, 25 Desember) ditandai merah, dengan namanya saat kursor diam di atasnya. Libur keagamaan yang tanggalnya berganti tiap tahun belum ikut.
- **Klik sebuah tanggal** untuk melihat nama harinya, berapa hari lagi, liburnya, dan jumlah pengingat di hari itu. Klik tanggal dari bulan sebelah untuk langsung pindah bulan.
- **Roda mouse** di atas kalender mengganti bulan.
- **Titik kecil** di bawah tanggal yang punya pengingat.
- **Klik kanan tanggal** lalu **Pasang pengingat di tanggal ini**: Start terbuka dengan kalimat pengingatnya sudah terisi.
- **Nomor minggu** bisa ditampilkan di kiri kalender (Pengaturan > Perilaku > Nomor minggu di kalender).
- Baris di bawah kalender kini menyebut libur terdekat, misalnya "Hari Raya Natal besok".

### Jam di bar

- **Arahkan kursor ke jam** untuk melihat tanggal lengkap, hari libur, jam kota yang kamu sematkan, dan pengingat berikutnya.
- **Titik kecil di pojok jam** saat ada pengingat dalam satu jam ke depan.

### Pusat cepat

- **Tiga ubin baru:** Lampu malam, Layar (layar kedua, resolusi, dan skala), dan Kunci.
- **Lama komputer menyala** ditampilkan di bawah info jaringan dan baterai.
- **Klik baris jaringan** untuk menyalin alamat IP komputer ini.
- **Puncak prosesor** beberapa detik terakhir tampil di kartu Prosesor.
- Di layar pendek atau skala tampilan besar, Pusat cepat bisa digulir.
- Sisa baterai kini tertulis "sisa sekitar 45 menit", tidak lagi "0 jam 45 menit".

### Pengaturan

- **Cadangkan pengaturan** ke satu file (pilihan, aplikasi yang disematkan, pengingat, dan catatan), lalu **Pulihkan** di komputer lain. Ada di Pengaturan > Tentang > Data.
- Bagian baru **Start dan kalender** di Pengaturan > Perilaku: mesin cari, sapaan, hari libur, dan nomor minggu.
- Daftar pintasan di Beranda Pengaturan kini menjelaskan pengingat berulang, hitung hari, sandi acak, pencarian situs, perintah komputer, dan pengingat dari kalender.

### Keandalan

- Gagal mengecek versi baru karena tidak ada internet tidak lagi dicatat sebagai kesalahan di log.
- Lebih dari 90 uji otomatis baru untuk pengingat, jawaban Start, tanggal, satuan, dan cadangan pengaturan, dijalankan di Windows oleh GitHub setiap ada perubahan.
- Pemakaian RAM tetap rendah: sekitar 60 MB saat diam dan sekitar 72 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 1.14.0

Semua gerak di Byte Bar dihaluskan:

- **Panel tumbuh dari tombolnya:** Start, Pusat cepat, dan kalender kini membesar dari arah tombol yang kamu klik, dan isinya menyusul sepersekian detik kemudian.
- **Kalender bergeser** ke kiri atau kanan saat kamu pindah bulan.
- **Batang prosesor, memori, dan disk** di Pusat cepat bergerak halus, tidak melompat.
- **Kartu pengingat** muncul dengan lonceng yang bergoyang dan lingkaran yang berdenyut dua kali, supaya terlihat walau sekilas.
- **Catatan yang beres:** bulatannya terisi dan dicentang, tulisannya dicoret, lalu barisnya menghilang pelan.
- **Start:** saat beralih dari beranda ke hasil pencarian, isinya naik pelan.
- **Tanpa gerak:** Pengaturan > Perilaku > Gaya gerak kini punya pilihan **Tanpa gerak**. Byte Bar juga ikut mati gerak kalau efek animasi dimatikan di Windows (Aksesibilitas > Efek visual).

## Yang baru di 1.13.0

- **Sapaan di Start:** Start kini membuka dengan sapaan sesuai waktu, misalnya "Selamat pagi, Rain", lalu satu baris ringkas tentang harimu: cuaca, pengingat berikutnya, catatan yang menunggu, atau sisa waktu fokus.
- **Ketik ? di Start:** muncul daftar semua yang bisa kamu ketik, dari pengingat sampai ubah satuan. Pilih salah satu untuk langsung mencobanya.
- **Start sepenuhnya lewat keyboard:** di beranda Start, panah bawah dan atas kini berpindah ke file terbaru, riwayat salinan, dan daftar aplikasi, lalu Enter membukanya. Enter di kotak yang masih kosong tidak membuka apa pun.
- **Dibangun dan diuji otomatis:** setiap perubahan kini dibangun dan diuji di Windows oleh GitHub, termasuk mencoba menjalankan Byte Bar di Windows sungguhan. Saat rilis baru diterbitkan, file unduhannya dilampirkan otomatis.

## Yang baru di 1.12.0

- **File terbaru di Start:** file yang baru kamu buka (dokumen, PDF, lembar kerja, gambar) tampil di Start bagian **File terbaru**. Ketik sebagian namanya, misalnya `anggaran`, lalu Enter untuk membukanya lagi. Daftarnya diambil dari catatan file terbaru milik Windows sendiri. Bisa dimatikan di Pengaturan > Perilaku > **File terbaru di Start**.
- **Jam kota lain di kalender:** ketik `jam tokyo` atau `waktu di london` di Start lalu Enter. Jam kota itu tampil di bawah tanggal di kalender, lengkap dengan selisihnya. Paling banyak tiga kota. Untuk melepasnya, ketik lagi lalu Enter, atau klik kanan jamnya di kalender.
- **Peringatan baterai:** di laptop, kartu muncul di atas ikon baterai saat baterai tinggal 20% dan 10%, lengkap dengan perkiraan sisa waktunya, lalu hilang sendiri begitu charger dicolok. Saat baterai penuh sambil diisi, Byte Bar memberi tahu bahwa charger sudah bisa dicabut. Bisa dimatikan di Pengaturan > Perilaku > **Peringatan baterai**.
- Kotak cari di Start kini menyebut file juga: "Cari aplikasi dan file, hitung, atau pasang pengingat".
- Pemakaian RAM tetap rendah: sekitar 58 MB saat diam dan sekitar 70 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 1.11.0

- **Riwayat salinan:** teks yang baru kamu salin (Ctrl + C) muncul di Start bagian **Baru disalin**. Klik salah satunya untuk menyalinnya lagi, lalu tempel seperti biasa. Ketik `salin` di Start untuk melihat 15 salinan terakhir, atau ketik sepotong isinya untuk mencarinya. Riwayat ini hanya ada di memori selama Byte Bar berjalan, tidak disimpan ke disk, dan salinan yang ditandai rahasia oleh pengelola kata sandi dilewati. Bisa dimatikan di Pengaturan > Perilaku > **Riwayat salinan di Start**.
- **Catatan cepat:** ketik `catat beli kado ibu` di Start lalu Enter. Catatan muncul di kalender. Klik bulatan di sampingnya kalau sudah beres. Ketik `catatan` di Start untuk melihat semuanya dan menyalin isinya.
- **Pemakaian komputer:** Pusat cepat kini menunjukkan pemakaian prosesor, memori, dan disk, diperbarui setiap 1,5 detik selama panel terbuka. Klik salah satunya untuk membuka Pengelola Tugas. Bisa disembunyikan di Pengaturan > Perilaku.
- **Layar laptop kecil:** di layar pendek seperti 1366 x 768, kalender yang panjang bisa digulir dan tidak lagi terpotong di atas layar.
- Pemakaian RAM tetap rendah: sekitar 58 MB saat diam dan sekitar 71 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 1.10.0

Start kini paham kalimat pendek, jadi tiga hal sehari-hari bisa selesai tanpa membuka aplikasi lain. Buka Start (Ctrl + Alt + Spasi), ketik, lalu tekan Enter.

- **Pengingat:** ketik `ingatkan 10 menit lagi angkat jemuran`, `ingatkan jam 7 malam telepon ibu`, `ingatkan besok jam 6 bayar listrik`, atau `timer 5 menit`. Pada waktunya bar berbunyi pelan dan kartu pengingat muncul di atas jam. Kartu itu tetap ada sampai kamu memilih **Selesai** atau **Tunda 10 menit**, jadi tidak terlewat walau kamu sedang jauh dari meja.
  - Pengingat yang menunggu terlihat di kalender dan di menu klik kanan jam, dan bisa dibatalkan dari sana.
  - Pengingat tetap tersimpan walau Byte Bar ditutup atau komputer dinyalakan ulang. Kalau waktunya lewat saat komputer mati, Byte Bar memberi tahu begitu dibuka lagi.
  - `jam 5` di sore hari berarti jam 17.00. Tulis `jam 5 pagi` kalau maksudnya besok pagi. Bahasa Inggris juga bisa: `remind me in 20 min to call mom`.
- **Ubah satuan:** `5 km ke mil`, `30 c ke f`, `2 kg ke lb`, `5 ons ke gram`, `1 gb ke mb`, `100 km/jam ke mph`, `1,5 jam ke menit`. Tekan Enter untuk menyalin hasilnya. Panjang, berat, isi, waktu, ukuran file, kecepatan, luas, dan suhu semuanya bisa.
- **Jam dunia:** `jam tokyo`, `waktu di london`, atau `jam berapa di mekah` menunjukkan jam di sana, harinya, dan selisihnya dengan jam di komputermu. Ada lebih dari 30 kota dan negara, termasuk WIB, WITA, dan WIT.
- Pemakaian RAM tetap rendah: sekitar 58 MB saat diam dan sekitar 68 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 1.9.1

Versi perbaikan. Seluruh kode diperiksa ulang dan dicoba dengan ribuan klik acak, dan celah-celah ini sudah ditutup:

- **Sembunyi otomatis:** saat ada jendela yang dimaksimalkan, bar kini tetap bisa dimunculkan lagi dengan mengarahkan kursor ke bawah layar. Sebelumnya jendela itu bisa dikira layar penuh, sehingga bar tidak mau muncul.
- **Start lewat tombol pintas** sekarang ikut memunculkan bar yang sedang tersembunyi.
- **Monitor:** saat layar sesaat padam atau kabel monitor dicabut dan dipasang lagi, bar tidak ikut hilang.
- **Pengaturan aman:** Byte Bar menyimpan cadangan pengaturan. Kalau file pengaturan rusak (misalnya komputer mati mendadak), aplikasi yang disematkan dan isi Saku diambil dari cadangan, bukan hilang.
- **Kalkulator di Start** tidak lagi bisa membuat Byte Bar tertutup saat diketik rumus yang sangat panjang.
- **Ikon dan nama aplikasi** tetap benar saat Windows memakai ulang nomor proses lama.
- **Lagu di bar** lebih stabil saat lagu berganti cepat, jadi judul lama tidak muncul lagi setelah judul baru.
- **Cuaca** mencoba lagi dengan tenang saat internet putus, dan kota yang kamu ketik sendiri tidak ditimpa tebakan otomatis.
- Pemakaian RAM tetap rendah: sekitar 58 MB saat diam dan sekitar 68 MB setelah panel dibuka, diukur dengan data contoh.

## Yang baru di 1.9.0

- **Cuaca di bar:** suhu sekarang tampil di samping jam dengan ikon cuacanya. Klik untuk membuka kalender, yang kini menunjukkan cuaca hari ini, suhu tertinggi dan terendah, serta perkiraan tiga hari ke depan. Arahkan kursor ke suhu untuk ringkasan seperti "Besok kemungkinan hujan".
- Kotanya ditebak dari zona waktu Windows, jadi tidak perlu izin lokasi. Kalau kurang tepat, ketik kota lain di Pengaturan > Perilaku > **Cuaca**, atau klik kanan suhu > Ganti kota. Satuan suhu bisa Otomatis, °C, atau °F. Datanya dari Open-Meteo, gratis dan tanpa akun, diperbarui setiap 30 menit.
- Cuaca bisa dimatikan di Pengaturan > Perilaku > **Cuaca di bar**, atau klik kanan suhu > Jangan tampilkan cuaca.
- **Kabar versi baru:** sehari sekali Byte Bar melihat halaman rilis di GitHub. Kalau ada versi baru, muncul satu tip pelan di atas tombol Start, lalu tautannya tetap ada di menu klik kanan tombol Start dan di Pengaturan > Tentang. Tidak ada yang diunduh tanpa kamu, dan pengecekannya bisa dimatikan di Pengaturan > Tentang.
- **Pusat cepat lebih rapi:** geser volume dan kecerahan kini sejajar dengan ikon dan angkanya, ikon di kotak tombol rata kiri dengan namanya, dan baris status jaringan serta baterai lebih tenang.
- RAM tetap hemat: diukur dengan data contoh, sekitar 52 MB saat diam dan sekitar 67 MB setelah panel dibuka.

## Yang baru di 1.8.1

- **Lebih hemat RAM:** diukur dengan data contoh, Byte Bar kini memakai sekitar 50 MB saat diam (sebelumnya sekitar 120 MB) dan sekitar 70 MB setelah Start, Pusat cepat, dan kalender dibuka (sebelumnya sekitar 155 MB). Exe tidak lagi dibongkar ke memori setiap kali dibuka, kodenya sudah siap jalan, dan sekitar 20 detik setelah panel ditutup memori yang tidak terpakai dikembalikan ke Windows. Angka di komputermu bisa sedikit berbeda.
- Exe sedikit lebih besar dan unduhannya sekitar 70 MB, tapi Byte Bar juga terbuka lebih cepat.

## Yang baru di 1.8.0

- **Bahasa Inggris:** semua teks Byte Bar kini ada dalam bahasa Indonesia dan Inggris. Saat pertama dibuka, Byte Bar mengikuti bahasa Windows. Ganti kapan saja di Pengaturan > Beranda atau Pengaturan > Tampilan > **Bahasa tampilan**. Byte Bar dibuka ulang sebentar, dan taskbar Windows tidak ikut muncul.
- Kalkulator di Start memakai titik desimal saat bahasa Inggris dipilih.

## Yang baru di 1.7.0

- **Lagu di bar:** lagu yang sedang diputar (Spotify, YouTube di browser, dan aplikasi musik lain) tampil langsung di bar dengan sampul, judul, dan equalizer yang bergerak. Arahkan kursor ke situ, dan judulnya berganti jadi tombol sebelumnya, putar/jeda, dan berikutnya di tempat yang sama, jadi bar tidak ikut bergeser. Saat lagu berganti, judul lama naik dan judul baru masuk dari bawah. Klik sampulnya untuk membuka Pusat cepat. Bisa dimatikan di Pengaturan > Perilaku > **Lagu di bar**, atau klik kanan lagu > Jangan tampilkan lagu di bar.
- Pengaturan > Tentang menjelaskan cara memakai lagu di bar.

## Yang baru di 1.6.0

Dua hal yang belum ada di taskbar lain:

- **Saku:** tempat titip file di bar. Seret file apa saja dari Explorer, browser, atau aplikasi lain ke bagian kosong bar, dan file itu dititipkan di Saku (ikon di samping panah, dengan angka jumlah file). Pindah ke aplikasi atau folder tujuan, buka Saku, lalu seret file keluar. **Seret semua** membawa semua file sekaligus. Klik dua kali untuk membuka file, dan X di ujung baris untuk mengeluarkannya dari Saku. File aslinya tidak dipindah atau dihapus. File `.exe` dan pintasan tetap disematkan seperti biasa. Saku bisa dimatikan di Pengaturan > Perilaku.
- **Fokus:** klik kanan jam, lalu pilih 15, 25, atau 50 menit (atau pilih di bawah kalender). Selama fokus, jam di bar menghitung mundur dan garis tipis di bawah bar terisi pelan-pelan. Aplikasi yang minta perhatian tidak langsung ditandai, baru ditandai setelah fokus selesai. Saat waktunya habis, bar berbunyi pelan dan memberi tahu bahwa waktunya istirahat. Tambah 5 menit atau hentikan lewat klik kanan jam.

Perbaikan lain:

- Panel yang isinya berubah (misalnya file dikeluarkan dari Saku) tetap menempel di atas bar.
- Beranda dan halaman Tentang di Pengaturan menjelaskan Saku dan Fokus.

## Yang baru di 1.5.0

- Ikon tray aplikasi lain sekarang ada di Byte Bar, di samping jam: Discord, OneDrive, antivirus, Steam, dan lainnya. Klik, klik ganda, dan klik kanan bekerja seperti di taskbar Windows, jadi menu aplikasinya tetap bisa dibuka.
- Ikon yang di Windows kamu taruh di luar panel tersembunyi langsung tampil di bar. Sisanya ada di tombol panah di samping jam, lengkap dengan namanya.
- Atur sendiri ikon mana yang tampil di bar lewat Pengaturan > Tampilan > Ikon tray, atau klik **Atur ikon** di panel panah.
- Fitur ini bisa dimatikan di Pengaturan > Perilaku > **Ikon tray aplikasi lain**. Ikon tetap juga terdaftar di taskbar Windows, jadi tidak ada yang hilang saat Byte Bar ditutup.

## Yang baru di 1.4.0

- Pratinjau jendela tidak cepat hilang lagi. Selama kursor ada di ikon, di pratinjau, atau di jalan di antara keduanya, pratinjau tetap terbuka, sama seperti di Windows. Pratinjau baru tertutup kira-kira setengah detik setelah kursor benar-benar pergi.
- Seret file ke ikon aplikasi di bar. Lepas di atas ikon untuk membuka file itu dengan aplikasinya, misalnya foto ke Photoshop atau dokumen ke Word. Kalau aplikasinya sudah terbuka, tahan file di atas ikon sebentar dan jendelanya maju, jadi kamu bisa melepas file langsung ke dalam jendela itu.
- Seret file `.exe` atau pintasan ke bagian kosong bar untuk menyematkannya di tempat kamu melepas.
- Aplikasi yang minta perhatian (misalnya pesan baru yang membuat ikon berkedip di taskbar Windows) diberi garis kuning di bawah ikonnya sampai kamu membukanya.
- Shift + klik ikon membuka jendela baru, sama seperti klik tengah.

## Yang baru di 1.3.0

- Kontrol musik: lagu yang sedang diputar (Spotify, YouTube di browser, dan aplikasi lain yang memakai kontrol media Windows) muncul di atas Pusat cepat, lengkap dengan sampul, tombol mundur, putar atau jeda, dan maju.
- Ikon aplikasi yang sedang memutar musik diberi tiga batang kecil yang bergerak, jadi kelihatan dari bar mana yang bersuara.
- Start lebih pintar: ada baris "Sering dipakai", aplikasi yang sering kamu buka naik ke atas saat mencari, hasil dikelompokkan jadi Aplikasi, Pengaturan, dan Web, dan tebakan yang lemah dibuang.
- Esc di Start menghapus pencarian dulu, Esc kedua baru menutup Start.
- Tooltip, teks baterai, dan catatan kalender dirapikan.
- Lebih stabil: warna aksen langsung ikut berubah saat kamu mengganti warna aksen Windows, dan bar memesan ulang ruangnya serta menyembunyikan taskbar Windows lagi setelah komputer bangun dari tidur.

## Yang baru di 1.2.0

- Tampilan baru: bar hitam pekat dengan garis tepi tipis, seperti pulau di Byte. Tidak ada lagi cahaya dan gradien ungu.
- Aplikasi yang sedang kamu pakai ditandai pelat gelap berisi namanya. Pelat itu meluncur saat kamu pindah aplikasi. Bisa dimatikan di Pengaturan > Tampilan > Nama aplikasi aktif.
- Warna aksen sekarang mengikuti warna aksen Windows. Warna lain tetap bisa dipilih di Pengaturan > Tampilan.
- Tombol Start, ikon aplikasi, panel, dan jendela Pengaturan ikut dirombak supaya serasi.
- Tetap ada dari 1.1.0: taskbar Windows langsung disembunyikan lagi kalau muncul saat bar diklik.

## Cara menjalankan

1. Ekstrak `ByteBar-windows-x64.zip`, lalu klik dua kali `ByteBar.exe`. Tidak perlu dipasang.
2. Kalau muncul layar biru "Windows protected your PC", klik **More info** lalu **Run anyway**. Ini muncul karena aplikasinya belum punya tanda tangan digital.
3. Saat pertama dibuka, jendela Pengaturan ikut muncul. Byte Bar langsung mengambil aplikasi yang kamu sematkan di taskbar Windows.

Butuh Windows 10 versi 1809 ke atas atau Windows 11, 64-bit.

## Fitur

- **Dua gaya bar:** Mengambang (pil di tengah) atau Penuh (selebar layar, bisa efek kaca). Ikon bisa di tengah atau di kiri, ukuran Kecil, Normal, atau Besar. Warna aksen mengikuti Windows atau pilih sendiri dari 5 warna.
- **Ikon aplikasi yang hidup:** membal saat diklik, titik di bawah ikon menunjukkan jumlah jendela, dan aplikasi yang aktif diberi pelat berisi namanya.
- **Pratinjau langsung:** diam di atas ikon untuk melihat isi jendela yang terbuka, lalu klik untuk pindah atau klik X untuk menutup. Pratinjau tetap terbuka selama kursor masih di ikon atau di pratinjau.
- **Seret file ke ikon** untuk membukanya dengan aplikasi itu, atau seret `.exe` dan pintasan ke bar untuk menyematkannya.
- **Seret untuk mengatur urutan** aplikasi yang disematkan. Klik kanan untuk menyematkan, melepas, atau menutup jendela. Klik tengah atau Shift + klik membuka jendela baru.
- **Start:** cari aplikasi, hitung langsung (misalnya `12*8+4` lalu Enter untuk menyalin hasilnya), ubah satuan, lihat jam di kota lain, pasang pengingat, buka halaman Pengaturan Windows, atau cari di web. Ada daftar semua aplikasi, folder cepat, dan tombol Kunci, Tidur, Keluar akun, Mulai ulang, Matikan (yang terakhir minta klik dua kali supaya tidak kepencet).
- **Ctrl + Alt + Spasi** membuka Start dari mana saja.
- **Pusat cepat:** kontrol musik yang sedang diputar, Wi-Fi, Bluetooth, mode gelap, hemat daya, tangkap layar, tampilkan desktop, slider volume dan kecerahan, info jaringan dan baterai.
- **Kalender:** jam dengan detik, kalender bulan dalam bahasa Indonesia, minggu ke berapa, dan hitungan hari menuju tahun baru.
- **Lagu di bar:** sampul, judul, dan equalizer lagu yang sedang diputar. Arahkan kursor untuk jeda atau ganti lagu.
- **Saku:** seret file ke bar untuk menitipkannya, lalu seret keluar ke folder, browser, atau chat.
- **Fokus:** hitung mundur 15, 25, atau 50 menit langsung di jam bar, dan tanda dari aplikasi lain ditahan sampai selesai.
- **Roda mouse di atas ikon status** untuk mengubah volume.
- **Sembunyi otomatis**, minggir sendiri saat ada aplikasi layar penuh, dan bisa tampil di semua monitor.
- **Mulai bersama Windows** bisa dinyalakan di Pengaturan > Perilaku.

## Taskbar Windows

Selama Byte Bar berjalan, taskbar bawaan Windows disembunyikan (bisa dimatikan di Pengaturan > Perilaku). Saat Byte Bar ditutup, atau kalau Byte Bar tiba-tiba mati, taskbar Windows dikembalikan otomatis.

Ikon kecil di pojok kanan taskbar Windows (tray, misalnya Discord atau antivirus) tampil di Byte Bar. Kalau suatu saat ada yang belum muncul, klik **Taskbar Windows** di panel panah, atau klik kanan di bagian kosong bar > **Tampilkan taskbar Windows sebentar**.

**Kalau taskbar Windows tidak muncul lagi:**

- Jalankan `ByteBar.exe` sekali lagi lalu keluar lewat klik kanan di bar > Keluar dari Byte Bar, atau
- Buka Command Prompt di folder Byte Bar lalu jalankan `ByteBar.exe --restore-taskbar`, atau
- Buka Settings > Personalization > Taskbar, lalu matikan "Automatically hide the taskbar".

## Menutup dan menghapus

- Keluar: klik kanan di bagian kosong bar > **Keluar dari Byte Bar**.
- Pengaturan dan catatan error ada di `%APPDATA%\ByteBar`. Hapus folder itu dan `ByteBar.exe` untuk menghapus semuanya. Kalau "Mulai bersama Windows" pernah dinyalakan, matikan dulu di Pengaturan.

## Yang belum diuji di Windows asli

Aplikasi ini dibuat dan diuji di komputer tanpa Windows. Semua panel, klik, hover, seret, dan Esc sudah dicoba dengan data contoh. Bagian yang bicara langsung ke Windows sudah berhasil dikompilasi tapi belum pernah dijalankan di Windows sungguhan:

- menyembunyikan dan mengembalikan taskbar Windows (termasuk perbaikan supaya tidak muncul lagi saat bar diklik), serta ruang layar yang dipesan untuk bar
- daftar jendela, ikon aplikasi asli, dan pratinjau langsung
- volume, kecerahan, mode gelap, baterai, dan nama Wi-Fi
- Ctrl + Alt + Spasi, daftar aplikasi Start (termasuk aplikasi Store), dan Mulai bersama Windows
- kontrol musik dan sampul lagu, warna aksen yang ikut berubah, dan pemulihan setelah komputer bangun dari tidur
- ikon tray aplikasi lain di bar: membaca ikon, gambar, dan teks dari aplikasi, meneruskan klik ke aplikasinya, dan mengikuti pilihan ikon tersembunyi di Windows 11
- Saku: menitipkan file yang diseret dari Explorer atau browser, menyeret file keluar ke Explorer dan aplikasi lain, dan ikon jenis file yang asli
- bunyi saat Fokus selesai
- lagu di bar: judul, sampul, dan tombol putar untuk aplikasi musik dan browser sungguhan
- pratinjau yang bertahan (posisi kursor dibaca langsung dari Windows), seret file dari Explorer ke ikon dan ke bar, membuka file di aplikasi Store, garis kuning untuk aplikasi yang minta perhatian, dan Shift + klik

Kalau ada yang aneh, kirim isi `%APPDATA%\ByteBar\log.txt` (kalau ada) supaya bisa dibetulkan.
