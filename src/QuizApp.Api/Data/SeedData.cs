namespace QuizApp.Api.Data;

/// <summary>
/// Data kurikulum contoh (seed) — terisolasi ketat per jenjang dan per bab semester.
/// Format ringkas:
///   # JENJANG|Nama Mapel|essay_mode
///   ## semester|periode(early_mid|mid_late)|nomor_bab|Judul Bab
///   MC|pertanyaan|opsi A|opsi B|opsi C|opsi D|kunci(A-D)|pembahasan
///   TF|pernyataan|Benar/Salah|pembahasan
///   ES|pertanyaan|kunci1;kunci2 (alias) atau kw:kata1;kata2;kata3|contoh jawaban
/// </summary>
public static class SeedData
{
    public const string Curriculum = """
# SD|Matematika SD|math_plain
## 1|early_mid|1|Bab 1: Penjumlahan dan Pengurangan
MC|Hasil dari 25 + 17 adalah...|42|32|43|52|A|25 + 17 = 42
MC|Hasil dari 50 - 23 adalah...|37|27|33|23|B|50 - 23 = 27
MC|Andi punya 12 kelereng, diberi 8 lagi. Kelereng Andi sekarang...|18|19|20|21|C|12 + 8 = 20
MC|Hasil dari 100 - 45 adalah...|65|45|50|55|D|100 - 45 = 55
TF|Hasil 9 + 6 sama dengan 15.|Benar|9 + 6 = 15
ES|Ibu membeli 15 jeruk lalu membeli lagi 10 jeruk. Berapa jumlah jeruk ibu?|25;25 buah;25 jeruk|25 jeruk
## 1|mid_late|2|Bab 2: Perkalian dan Pembagian
MC|Hasil dari 6 x 7 adalah...|42|36|48|49|A|6 x 7 = 42
MC|Hasil dari 36 : 4 adalah...|8|9|7|6|B|36 : 4 = 9
MC|Ada 5 kotak, tiap kotak berisi 8 pensil. Jumlah pensil...|35|45|40|48|C|5 x 8 = 40
MC|Hasil dari 81 : 9 adalah...|7|8|10|9|D|81 : 9 = 9
TF|Hasil 4 x 5 sama dengan 25.|Salah|4 x 5 = 20
ES|Berapakah hasil 12 x 3?|36|12 x 3 = 36
## 2|early_mid|3|Bab 3: Pecahan Sederhana
MC|Setengah dari 10 adalah...|5|2|10|20|A|1/2 x 10 = 5|IMG:/quiz/img/math_pecahan_setengah.jpg
MC|Pecahan yang senilai dengan 1/2 adalah...|1/3|2/4|3/4|1/4|B|2/4 = 1/2
MC|1/4 + 1/4 = ...|1/8|2/8|1/2|1|C|1/4 + 1/4 = 2/4 = 1/2
MC|Ibu membeli 1/2 kg gula dan 1/2 kg tepung. Total berat belanjaan ibu adalah...|2 kg|1,5 kg|0,5 kg|1 kg|D|1/2 + 1/2 = 1 kg
TF|Pecahan 3/4 lebih besar daripada 1/4.|Benar|3 bagian lebih banyak dari 1 bagian
ES|Kakak memotong kue menjadi 2 bagian sama besar dan memakan 1 bagian. Berapa bagian kue yang dimakan kakak? (tulis dalam pecahan atau desimal)|1/2;0,5;setengah|1/2 atau 0,5|IMG:/quiz/img/math_pecahan_setengah.jpg
## 2|mid_late|4|Bab 4: Luas dan Keliling Bangun Datar
MC|Keliling persegi dengan sisi 5 cm adalah...|20 cm|25 cm|10 cm|15 cm|A|4 x 5 = 20 cm|IMG:/quiz/img/math_bangun_datar.jpg
MC|Luas persegi panjang dengan panjang 6 cm dan lebar 4 cm adalah...|20 cm2|24 cm2|10 cm2|28 cm2|B|6 x 4 = 24 cm2
MC|Bangun datar yang memiliki 3 sisi disebut...|persegi|lingkaran|segitiga|trapesium|C|Segitiga memiliki 3 sisi|IMG:/quiz/img/math_bangun_datar.jpg
MC|Luas persegi dengan sisi 3 cm adalah...|6 cm2|12 cm2|3 cm2|9 cm2|D|3 x 3 = 9 cm2
TF|Persegi memiliki 4 sisi yang sama panjang.|Benar|Semua sisi persegi sama panjang|IMG:/quiz/img/math_bangun_datar.jpg
ES|Berapa luas persegi yang sisinya 5 cm? (cukup tulis seperti: 25 cm2)|25 cm2|25 cm2

# SD|IPA SD|standard
## 1|early_mid|1|Bab 1: Bagian Tubuh Tumbuhan
MC|Bagian tumbuhan yang berfungsi menyerap air dan zat hara dari dalam tanah adalah...|Akar|Batang|Daun|Bunga|A|Akar menyerap air dan zat hara|IMG:/quiz/img/ipa_tumbuhan.jpg
MC|Tempat terjadinya fotosintesis pada tumbuhan adalah...|Akar|Daun|Batang|Buah|B|Fotosintesis terjadi di daun|IMG:/quiz/img/ipa_tumbuhan.jpg
MC|Bagian tumbuhan yang menjadi calon buah adalah...|Akar|Daun|Bunga|Batang|C|Bunga berkembang menjadi buah|IMG:/quiz/img/ipa_tumbuhan.jpg
MC|Zat hijau daun disebut...|Stomata|Xilem|Floem|Klorofil|D|Klorofil adalah zat hijau daun
TF|Batang berfungsi sebagai jalan pengangkutan air dari akar ke daun.|Benar|Batang mengangkut air dan zat makanan
ES|Proses tumbuhan membuat makanan sendiri dengan bantuan cahaya matahari disebut...|fotosintesis|Fotosintesis
## 1|mid_late|2|Bab 2: Hewan dan Makanannya
MC|Hewan pemakan tumbuhan disebut...|Herbivora|Karnivora|Omnivora|Insektivora|A|Herbivora memakan tumbuhan
MC|Contoh hewan karnivora adalah...|Sapi|Harimau|Kambing|Kelinci|B|Harimau memakan daging
MC|Ayam memakan biji-bijian dan cacing, maka ayam termasuk...|Herbivora|Karnivora|Omnivora|Pengurai|C|Omnivora memakan tumbuhan dan hewan
MC|Komodo adalah hewan langka asli Indonesia yang berasal dari pulau...|Kalimantan|Sumatera|Papua|Komodo|D|Komodo hidup di Pulau Komodo, NTT
TF|Kambing termasuk hewan karnivora.|Salah|Kambing adalah herbivora
ES|Sebutkan sebutan untuk hewan pemakan segala (tumbuhan dan daging)!|omnivora|Omnivora
## 2|early_mid|3|Bab 3: Wujud Benda
MC|Es batu termasuk benda berwujud...|Padat|Cair|Gas|Plasma|A|Es batu adalah benda padat|IMG:/quiz/img/ipa_wujud_benda.jpg
MC|Perubahan wujud dari cair menjadi padat disebut...|Mencair|Membeku|Menguap|Mengembun|B|Air menjadi es = membeku|IMG:/quiz/img/ipa_wujud_benda.jpg
MC|Air yang dipanaskan terus-menerus akan...|Membeku|Mengembun|Menguap|Menyublim|C|Air mendidih lalu menguap|IMG:/quiz/img/ipa_wujud_benda.jpg
MC|Kapur barus yang lama-lama habis mengalami peristiwa...|Mencair|Membeku|Mengembun|Menyublim|D|Padat langsung menjadi gas
TF|Mentega yang dipanaskan akan mencair.|Benar|Padat menjadi cair = mencair
ES|Perubahan wujud dari gas menjadi cair disebut...|mengembun;pengembunan|Mengembun
## 2|mid_late|4|Bab 4: Sumber Energi
MC|Sumber energi terbesar bagi bumi adalah...|Matahari|Bulan|Angin|Air|A|Matahari adalah sumber energi utama
MC|Kincir angin mengubah energi angin menjadi energi...|Kimia|Gerak|Bunyi|Cahaya|B|Kincir berputar menghasilkan gerak
MC|Contoh sumber energi yang tidak dapat diperbarui adalah...|Matahari|Angin|Minyak bumi|Air|C|Minyak bumi akan habis
MC|Lampu senter mengubah energi listrik menjadi energi...|Gerak|Bunyi|Panas saja|Cahaya|D|Senter menghasilkan cahaya
TF|Angin termasuk sumber energi yang dapat diperbarui.|Benar|Angin selalu tersedia
ES|Sebutkan sumber energi utama bagi tumbuhan untuk berfotosintesis!|matahari;cahaya matahari;sinar matahari|Cahaya matahari

# SD|Bahasa Indonesia SD|standard
## 1|early_mid|1|Bab 1: Huruf dan Kata
MC|Huruf vokal dalam bahasa Indonesia adalah...|a, i, u, e, o|b, c, d, f, g|a, b, c, d, e|k, l, m, n, o|A|Huruf vokal: a, i, u, e, o
MC|Kata "buku" terdiri atas ... suku kata.|1|2|3|4|B|bu-ku = 2 suku kata
MC|Lawan kata "besar" adalah...|Tinggi|Panjang|Kecil|Luas|C|Besar >< kecil
MC|Persamaan kata "pandai" adalah...|Bodoh|Malas|Rajin|Pintar|D|Pandai = pintar
TF|Kata "senang" memiliki arti yang sama dengan kata "gembira".|Benar|Senang = gembira
ES|Apa lawan kata dari "panas"?|dingin|Dingin
## 1|mid_late|2|Bab 2: Kalimat Sederhana
MC|Tanda baca di akhir kalimat tanya adalah...|Tanda tanya (?)|Titik (.)|Koma (,)|Seru (!)|A|Kalimat tanya diakhiri tanda tanya|IMG:/quiz/img/indo_tanda_baca.jpg
MC|"Ibu memasak nasi." Kata yang menunjukkan pelaku adalah...|memasak|Ibu|nasi|di dapur|B|Ibu adalah subjek/pelaku
MC|Kalimat perintah biasanya diakhiri tanda...|Titik dua (:)|Koma (,)|Seru (!)|Tanya (?)|C|Kalimat perintah diakhiri tanda seru|IMG:/quiz/img/indo_tanda_baca.jpg
MC|Kata tanya untuk menanyakan tempat adalah...|Siapa|Kapan|Mengapa|Di mana|D|Di mana menanyakan tempat
TF|Huruf pertama di awal kalimat ditulis dengan huruf kapital.|Benar|Awal kalimat memakai huruf kapital
ES|Tanda baca apa yang dipakai di akhir kalimat berita?|titik;tanda titik|Titik (.)|IMG:/quiz/img/indo_tanda_baca.jpg
## 2|early_mid|3|Bab 3: Membaca Cerita
MC|Tokoh yang berwatak baik dalam cerita disebut...|Protagonis|Antagonis|Figuran|Narator|A|Protagonis = tokoh baik
MC|Tempat dan waktu terjadinya cerita disebut...|Tokoh|Latar|Amanat|Alur|B|Latar = tempat dan waktu
MC|Pesan yang ingin disampaikan pengarang disebut...|Tema|Tokoh|Amanat|Latar|C|Amanat = pesan cerita
MC|Cerita Kancil dan Buaya termasuk jenis cerita...|Biografi|Legenda|Mite|Fabel|D|Fabel = cerita hewan
TF|Fabel adalah cerita yang tokohnya hewan.|Benar|Fabel menokohkan hewan
ES|Cerita yang tokoh-tokohnya hewan disebut...|fabel|Fabel
## 2|mid_late|4|Bab 4: Menulis Surat dan Puisi
MC|Bagian surat yang berisi salam pembuka adalah...|Pembuka|Isi|Penutup|Tanda tangan|A|Salam ada di bagian pembuka
MC|Puisi terdiri atas baris-baris yang disebut...|Paragraf|Larik|Kalimat|Alinea|B|Baris puisi disebut larik
MC|Kumpulan larik dalam puisi disebut...|Rima|Diksi|Bait|Majas|C|Bait = kumpulan larik
MC|Persamaan bunyi di akhir larik puisi disebut...|Bait|Larik|Diksi|Rima|D|Rima = persamaan bunyi
TF|Surat untuk teman termasuk surat resmi.|Salah|Surat untuk teman adalah surat pribadi
ES|Kumpulan beberapa larik dalam puisi disebut...|bait|Bait

# SD|Fiqih SD|standard
## 1|early_mid|1|Bab 1: Rukun Islam dan Thaharah
MC|Rukun Islam yang pertama adalah...|Mengucapkan dua kalimah syahadat|Mendirikan shalat|Membayar zakat|Puasa Ramadhan|A|Rukun Islam pertama adalah membaca dua kalimah syahadat
MC|Bersuci dari hadas dan najis dalam Islam disebut...|Tayamum|Thaharah|Istinja|Wudhu|B|Thaharah artinya bersuci
MC|Air yang sah digunakan untuk berwudhu adalah air yang...|Kotor|Berwarna pekat|Suci dan menyucikan|Terkena najis|C|Hanya air suci menyucikan yang sah untuk wudhu
MC|Sebelum shalat kita wajib bersuci dari hadas kecil dengan cara...|Mandi biasa|Keramas|Mencuci tangan saja|Berwudhu|D|Wudhu menyucikan diri dari hadas kecil
TF|Membersihkan kotoran setelah buang air kecil atau besar disebut istinja.|Benar|Istinja adalah membersihkan kotoran setelah buang air
ES|Ada berapa jumlah rukun Islam?|5;lima;5 perkara|5 rukun Islam
## 1|mid_late|2|Bab 2: Shalat Fardhu dan Berjamaah
MC|Shalat fardhu yang berjumlah 3 rakaat adalah...|Maghrib|Subuh|Dzuhur|Isya|A|Shalat Maghrib terdiri atas 3 rakaat|IMG:/quiz/img/fiqih_rakaat_shalat.jpg
MC|Pahala shalat berjamaah lebih utama dibanding shalat sendirian sebanyak...|10 derajat|27 derajat|50 derajat|70 derajat|B|Shalat berjamaah berlipat 27 derajat|IMG:/quiz/img/fiqih_masjid.jpg
MC|Orang yang memimpin shalat berjamaah disebut...|Makmum|Muazin|Imam|Khatib|C|Imam memimpin di depan jamaah|IMG:/quiz/img/fiqih_masjid.jpg
MC|Tanda panggilan masuknya waktu shalat fardhu adalah...|Iqamah|Kultum|Zikir|Azan|D|Azan menyerukan masuknya waktu shalat
TF|Shalat Subuh terdiri atas dua rakaat.|Benar|Subuh 2 rakaat|IMG:/quiz/img/fiqih_rakaat_shalat.jpg
ES|Berapa jumlah total rakaat shalat fardhu dalam sehari semalam?|17;17 rakaat|17 rakaat (2+4+4+3+4)|IMG:/quiz/img/fiqih_rakaat_shalat.jpg
## 2|early_mid|3|Bab 3: Puasa Ramadhan dan Sunnah
MC|Puasa yang hukumnya wajib bagi setiap muslim yang baligh dan mampu adalah puasa...|Ramadhan|Senin Kamis|Arafah|Syawal|A|Puasa di bulan Ramadhan wajib
MC|Waktu makan sahur berakhir ketika mulai masuk waktu azan...|Maghrib|Subuh|Dzuhur|Ashar|B|Sahur berakhir saat fajar atau azan Subuh
MC|Shalat sunnah yang dikerjakan pada malam hari di bulan Ramadhan adalah shalat...|Tahajud|Dhuha|Tarawih|Istikharah|C|Shalat tarawih dikerjakan di bulan Ramadhan
MC|Amalan sunnah saat berbuka puasa dianjurkan mendahulukan memakan buah...|Apel|Jeruk|Anggur|Kurma|D|Sunnah berbuka dengan kurma
TF|Makan dan minum dengan sengaja membatalkan puasa.|Benar|Makan minum dengan sengaja membatalkan puasa
ES|Menahan diri dari makan dan minum dari terbit fajar hingga terbenam matahari disebut...|puasa;shaum|Puasa (shaum)
## 2|mid_late|4|Bab 4: Zakat Fitrah dan Adab Islami
MC|Zakat yang wajib dikeluarkan pada bulan Ramadhan sebelum shalat Idul Fitri adalah...|Zakat Fitrah|Zakat Mal|Zakat Pertanian|Zakat Emas|A|Zakat fitrah ditunaikan di bulan Ramadhan
MC|Adab makan seorang muslim yang diajarkan Rasulullah adalah menggunakan tangan...|Kiri|Kanan|Kedua tangan|Bebas|B|Makan dengan tangan kanan
MC|Sebelum masuk ke kamar mandi kita melangkah dengan kaki...|Kanan|Bebas|Kiri|Lompat|C|Adab masuk kamar mandi mendahulukan kaki kiri
MC|Ucapan salam lengkap yang diajarkan dalam Islam adalah...|Selamat pagi|Halo teman-teman|Sampai jumpa|Assalamu'alaikum warahmatullahi wabarakatuh|D|Salam Islami mendoakan keselamatan
TF|Zakat fitrah di Indonesia umumnya dibayarkan dengan makanan pokok berupa beras.|Benar|Beras adalah makanan pokok di Indonesia
ES|Apa ucapan yang dibaca seorang muslim sebelum memulai suatu kebaikan?|bismillah;bismillahirrahmanirrahim|Bismillah / Bismillahirrahmanirrahim

# SD|Pendidikan Pancasila SD|standard
## 1|early_mid|1|Bab 1: Simbol dan Nilai-Nilai Pancasila
MC|Dasar negara Republik Indonesia adalah...|Pancasila|UUD 1945|Bhinneka Tunggal Ika|Garuda|A|Pancasila adalah dasar negara Republik Indonesia|IMG:/quiz/img/pancasila_bintang.jpg
MC|Simbol sila keempat Pancasila adalah...|Bintang|Kepala Banteng|Pohon Beringin|Rantai|B|Sila keempat dilambangkan dengan Kepala Banteng
MC|Mengutamakan musyawarah untuk mencapai mufakat merupakan pengamalan sila ke-...|1|2|4|5|C|Musyawarah mufakat adalah nilai sila keempat
MC|Padi dan kapas pada sila kelima melambangkan kebutuhan...|Pangan dan tempat tinggal|Kendaraan dan pakaian|Pendidikan dan hiburan|Pangan dan sandang|D|Padi melambangkan pangan dan kapas melambangkan sandang
TF|Semboyan negara Indonesia adalah Bhinneka Tunggal Ika.|Benar|Artinya berbeda-beda tetapi tetap satu jua
ES|Apa simbol dari sila ketiga Pancasila yang berbunyi Persatuan Indonesia?|pohon beringin;beringin|Pohon Beringin
## 1|mid_late|2|Bab 2: Hak, Kewajiban, dan Norma
MC|Segala sesuatu yang harus kita kerjakan dengan tanggung jawab disebut...|Kewajiban|Hak|Hadiah|Imbalan|A|Kewajiban adalah sesuatu yang harus dilaksanakan
MC|Mendapatkan pengajaran dan bimbingan dari guru di sekolah adalah...|Kewajiban siswa|Hak siswa|Hukuman siswa|Tugas piket|B|Siswa berhak memperoleh ilmu dan bimbingan guru
MC|Norma yang bersumber dari hati nurani manusia disebut norma...|Hukum|Kesopanan|Kesusilaan|Adat|C|Norma kesusilaan berasal dari suara hati nurani
MC|Pelaksanaan hak dan kewajiban dalam kehidupan bermasyarakat harus berjalan...|Mendahulukan hak saja|Mengabaikan aturan|Sesuka hati|Seimbang|D|Kewajiban dan hak harus dijalankan secara seimbang
TF|Datang ke sekolah tepat waktu termasuk kewajiban siswa dalam menaati tata tertib.|Benar|Kedisiplinan adalah bagian dari kewajiban siswa
ES|Apa yang harus didahulukan sebelum menuntut hak kita?|kewajiban|Kewajiban
## 2|early_mid|3|Bab 3: Keberagaman Budaya Nusantara
MC|Rumah adat tradisional khas suku Minangkabau di Sumatera Barat adalah...|Rumah Gadang|Rumah Joglo|Rumah Honai|Rumah Kebaya|A|Rumah Gadang beratap melengkung runcing khas Minangkabau
MC|Alat musik tradisional dari bambu asal Jawa Barat yang dimainkan dengan digoyangkan adalah...|Sasando|Angklung|Gamelan|Kolintang|B|Angklung adalah warisan budaya dunia dari Jawa Barat|IMG:/quiz/img/seni_angklung.jpg
MC|Bahasa pemersatu seluruh suku bangsa di Indonesia adalah...|Bahasa daerah|Bahasa asing|Bahasa Indonesia|Bahasa isyarat|C|Bahasa Indonesia ditetapkan sebagai bahasa persatuan
MC|Sikap yang tepat terhadap keberagaman suku, bahasa, dan budaya teman di sekolah adalah...|Mengejek perbedaan|Memilih satu suku saja|Merasa paling hebat|Saling menghormati dan rukun|D|Toleransi dan saling menghormati memperkuat persatuan
TF|Kain batik Indonesia telah diakui UNESCO sebagai warisan budaya takbenda dunia.|Benar|Hari Batik Nasional diperingati setiap 2 Oktober
ES|Apa arti dari semboyan Bhinneka Tunggal Ika?|berbeda-beda tetapi tetap satu jua;berbeda tetapi tetap satu|Berbeda-beda tetapi tetap satu jua
## 2|mid_late|4|Bab 4: Persatuan, Gotong Royong, dan NKRI
MC|Peristiwa ikrar persatuan pemuda Indonesia pada 28 Oktober 1928 disebut...|Sumpah Pemuda|Proklamasi|Hari Pahlawan|Hari Kartini|A|Sumpah Pemuda mengikrarkan satu nusa, satu bangsa, satu bahasa
MC|Kegiatan bekerja bersama-sama secara sukarela demi kepentingan bersama disebut...|Persaingan|Gotong royong|Individualisme|Kompetisi|B|Gotong royong adalah ciri khas persatuan bangsa Indonesia
MC|Hari Lahir Pancasila diperingati setiap tanggal...|17 Agustus|28 Oktober|1 Juni|10 November|C|1 Juni diperingati sebagai Hari Lahir Pancasila
MC|Menjaga keutuhan Negara Kesatuan Republik Indonesia (NKRI) merupakan tanggung jawab...|Presiden saja|TNI dan Polri saja|Guru saja|Seluruh warga negara Indonesia|D|Semua warga negara berkewajiban menjaga keutuhan NKRI
TF|Kerja bakti membersihkan lingkungan sekolah dapat mempererat persatuan.|Benar|Kerja sama menumbuhkan kerukunan
ES|Setiap tanggal berapakah Hari Kemerdekaan Republik Indonesia diperingati?|17 agustus;17 agustus 1945|17 Agustus|IMG:/quiz/img/pancasila_bendera.jpg

# SD|Pendidikan Lingkungan dan Budaya Jakarta (PLBJ) SD|standard
## 1|early_mid|1|Bab 1: Kesenian, Lagu, dan Permainan Betawi
MC|Boneka raksasa yang menjadi ikon budaya khas Betawi Jakarta adalah...|Ondel-Ondel|Wayang Golek|Reog|Barong|A|Ondel-Ondel adalah boneka raksasa kebanggaan masyarakat Betawi|IMG:/quiz/img/plbj_ondel_ondel.jpg
MC|Orkes musik tradisional khas Betawi yang memadukan gambang, kromong, dan tehyan adalah...|Angklung|Gambang Kromong|Sasando|Gamelan Bali|B|Gambang Kromong adalah musik tradisional khas Betawi
MC|Permainan tradisional Betawi melompat satu kaki pada kotak-kotak di tanah disebut...|Congklak|Gasing|Dampu Bulan|Gundu|C|Dampu Bulan (engklek) melatih keseimbangan dan sportivitas
MC|Tradisi adu pantun dan jurus silat khas Betawi pada acara pernikahan adat disebut...|Lenong|Tanjidor|Marawis|Palang Pintu|D|Palang Pintu memadukan silat, pantun, dan sholawat
TF|Lagu Kicir-Kicir dan Jali-Jali merupakan lagu daerah khas Betawi.|Benar|Keduanya adalah lagu rakyat Betawi yang populer
ES|Apa nama boneka raksasa yang menjadi ikon kesenian khas Betawi?|ondel-ondel;ondel ondel|Ondel-Ondel
## 1|mid_late|2|Bab 2: Kuliner, Rumah Adat, dan Ornamen Betawi
MC|Makanan khas Betawi yang terbuat dari beras ketan, telur, ebi, dan serundeng kelapa adalah...|Kerak Telor|Pempek|Gudeg|Papeda|A|Kerak Telor adalah kuliner legendaris khas Betawi
MC|Minuman tradisional rempah halal khas Betawi tanpa alkohol yang berwarna merah dari kayu secang adalah...|Es Dawet|Bir Pletok|Wedang Uwuh|Bandrek|B|Bir Pletok adalah minuman herbal halal penyehat badan khas Betawi
MC|Nama rumah adat tradisional masyarakat Betawi adalah...|Rumah Joglo|Rumah Gadang|Rumah Kebaya|Rumah Honai|C|Rumah Kebaya (Bapang) adalah rumah adat tradisional Betawi|IMG:/quiz/img/plbj_rumah_kebaya.jpg
MC|Ornamen ukiran kayu berbentuk segitiga berjajar di tepi atap Rumah Kebaya disebut...|Ukiran Naga|Kembang Kelapa|Pintu Gebyok|Gigi Balang|D|Gigi Balang melambangkan jujur, rajin, ulet, dan sabar|IMG:/quiz/img/plbj_rumah_kebaya.jpg
TF|Bir Pletok khas Betawi halal diminum karena terbuat dari rempah alami tanpa alkohol.|Benar|Bir Pletok terbuat dari jahe, kayu secang, serai, dan kapulaga
ES|Apa nama minuman rempah halal khas Betawi yang terbuat dari jahe dan kayu secang?|bir pletok|Bir Pletok
## 2|early_mid|3|Bab 3: Sejarah, Ikon, dan Wisata Budaya Jakarta
MC|Hari Ulang Tahun (HUT) Kota Jakarta diperingati setiap tanggal...|22 Juni|17 Agustus|10 November|1 Juni|A|22 Juni 1527 diperingati sebagai hari lahir Kota Jakarta (Jayakarta)
MC|Panglima Islam yang menamai pelabuhan Sunda Kelapa menjadi Jayakarta adalah...|Gajah Mada|Fatahillah|Diponegoro|Sudirman|B|Fatahillah membebaskan Sunda Kelapa dan menamainya Jayakarta
MC|Maskot flora dan fauna resmi Provinsi DKI Jakarta adalah...|Apel dan Cenderawasih|Durian dan Harimau|Salak Condet dan Elang Bondol|Melati dan Komodo|C|Salak Condet dan Elang Bondol adalah maskot resmi DKI Jakarta
MC|Perkampungan pelestarian budaya asli Betawi yang terletak di Jakarta Selatan adalah...|Kota Tua|Ancol|Ragunan|Setu Babakan|D|Setu Babakan di Jagakarsa melestarikan adat dan kuliner Betawi
TF|Monumen Nasional (Monas) dan Masjid Istiqlal merupakan ikon penting di pusat Kota Jakarta.|Benar|Keduanya berada di kawasan pusat Kota Jakarta|IMG:/quiz/img/plbj_monas.jpg
ES|Setiap tanggal berapakah Hari Ulang Tahun Kota Jakarta diperingati?|22 juni|22 Juni
## 2|mid_late|4|Bab 4: Pelestarian Lingkungan dan Transportasi Jakarta
MC|Angkutan bus cepat berjalur khusus di DKI Jakarta disebut...|TransJakarta|Andong|Becak|Perahu Klotok|A|TransJakarta adalah layanan bus rapid transit andalan Jakarta
MC|Lubang vertikal di tanah berisi sampah organik untuk mempercepat resapan air hujan disebut...|Selokan|Biopori|Kolam|Parit|B|Lubang resapan biopori membantu mencegah banjir dan menyuburkan tanah
MC|Sistem integrasi pembayaran transportasi umum di DKI Jakarta dikenal dengan nama...|Kartu Pos|Tiket Bioskop|JakLingko|Kupon Belanja|C|JakLingko mengintegrasikan TransJakarta, Mikrotrans, MRT, dan LRT
MC|Prinsip pengelolaan sampah ramah lingkungan 3R terdiri atas...|Run, Read, Rest|Rebut, Rusak, Rombak|Rapi, Ramah, Ringkas|Reduce, Reuse, Recycle|D|Reduce (kurangi), Reuse (gunakan kembali), Recycle (daur ulang)
TF|Saat naik MRT atau TransJakarta, kita wajib mendahulukan penumpang yang turun terlebih dahulu.|Benar|Mendahulukan penumpang turun menjaga ketertiban dan keselamatan
ES|Apa nama sungai besar yang membelah Kota Jakarta dari selatan hingga Teluk Jakarta?|ciliwung;sungai ciliwung|Sungai Ciliwung

# SMP|Matematika SMP|math_plain
## 1|early_mid|1|Bab 1: Bilangan Bulat
MC|Hasil dari -8 + 15 adalah...|7|-7|23|-23|A|-8 + 15 = 7
MC|Hasil dari (-6) x 4 adalah...|24|-24|10|-10|B|negatif x positif = negatif
MC|Suhu pagi 5 derajat, siang naik 7 derajat. Suhu siang...|2 derajat|10 derajat|12 derajat|35 derajat|C|5 + 7 = 12
MC|Hasil dari 20 : (-5) adalah...|4|5|-5|-4|D|positif : negatif = negatif
TF|Hasil dari (-3) x (-3) adalah 9.|Benar|negatif x negatif = positif
ES|Berapakah hasil dari 2 pangkat 3? (cukup tulis angka)|8|2 x 2 x 2 = 8
## 1|mid_late|2|Bab 2: Aljabar Dasar
MC|Jika x + 5 = 12, maka x = ...|7|17|5|12|A|x = 12 - 5 = 7
MC|Bentuk sederhana dari 3a + 2a adalah...|6a|5a|5|a5|B|3a + 2a = 5a
MC|Jika 2x = 18, maka x = ...|36|16|9|20|C|x = 18 : 2 = 9
MC|Nilai dari 4y jika y = 3 adalah...|7|34|43|12|D|4 x 3 = 12
TF|Bentuk 2x + 3y dapat disederhanakan menjadi 5xy.|Salah|Suku tidak sejenis tidak bisa dijumlahkan
ES|Jika 3x - 4 = 11, berapakah nilai x?|5;x=5|3x = 15, x = 5
## 2|early_mid|3|Bab 3: Teorema Pythagoras
MC|Segitiga siku-siku dengan sisi 3 cm dan 4 cm memiliki sisi miring...|5 cm|6 cm|7 cm|12 cm|A|akar(9 + 16) = 5|IMG:/quiz/img/smp_pythagoras.jpg
MC|Sisi terpanjang segitiga siku-siku disebut...|Alas|Hipotenusa|Tinggi|Garis berat|B|Sisi miring = hipotenusa|IMG:/quiz/img/smp_pythagoras.jpg
MC|Jika sisi miring 10 cm dan satu sisi 6 cm, sisi lainnya...|4 cm|16 cm|8 cm|12 cm|C|akar(100 - 36) = 8
MC|Tripel Pythagoras di bawah ini yang benar adalah...|2, 3, 4|4, 5, 6|5, 6, 7|5, 12, 13|D|25 + 144 = 169
TF|Pada segitiga siku-siku berlaku c2 = a2 + b2 (c sisi miring).|Benar|Teorema Pythagoras|IMG:/quiz/img/smp_pythagoras.jpg
ES|Berapa akar dari 49? (cukup tulis angka)|7|akar 49 = 7
## 2|mid_late|4|Bab 4: Lingkaran
MC|Garis yang menghubungkan pusat dengan tepi lingkaran disebut...|Jari-jari|Diameter|Busur|Tali busur|A|Jari-jari dari pusat ke tepi
MC|Diameter lingkaran sama dengan ... kali jari-jari.|1|2|3|4|B|d = 2r
MC|Nilai pi yang sering dipakai adalah...|2,14|3,41|3,14|4,13|C|pi kira-kira 3,14
MC|Keliling lingkaran berjari-jari 7 cm (pi = 22/7) adalah...|22 cm|154 cm|49 cm|44 cm|D|2 x 22/7 x 7 = 44
TF|Luas lingkaran dirumuskan pi x r x r.|Benar|L = pi r2
ES|Berapakah luas lingkaran berjari-jari 7 cm dengan pi = 22/7? (contoh: 154 cm2)|154 cm2|22/7 x 7 x 7 = 154 cm2

# SMP|IPA Terpadu SMP|standard
## 1|early_mid|1|Bab 1: Besaran dan Satuan
MC|Satuan baku untuk panjang dalam SI adalah...|Meter|Kilogram|Sekon|Kelvin|A|Panjang: meter
MC|Satuan SI untuk massa adalah...|Gram|Kilogram|Ton|Ons|B|Massa: kilogram
MC|Alat ukur waktu adalah...|Neraca|Termometer|Stopwatch|Mistar|C|Waktu diukur dengan stopwatch
MC|Suhu dalam SI dinyatakan dalam satuan...|Celsius|Fahrenheit|Reamur|Kelvin|D|Satuan SI suhu: kelvin
TF|Panjang, massa, dan waktu termasuk besaran pokok.|Benar|Ketiganya besaran pokok
ES|Alat untuk mengukur suhu disebut...|termometer|Termometer
## 1|mid_late|2|Bab 2: Sel dan Organisme
MC|Unit terkecil penyusun makhluk hidup adalah...|Sel|Jaringan|Organ|Sistem organ|A|Sel adalah unit terkecil|IMG:/quiz/img/smp_sel_tumbuhan.jpg
MC|Bagian sel yang mengatur seluruh kegiatan sel adalah...|Membran sel|Inti sel|Sitoplasma|Vakuola|B|Inti sel = pusat pengatur|IMG:/quiz/img/smp_sel_tumbuhan.jpg
MC|Organel yang hanya dimiliki sel tumbuhan adalah...|Mitokondria|Ribosom|Kloroplas|Inti sel|C|Kloroplas tempat fotosintesis|IMG:/quiz/img/smp_sel_tumbuhan.jpg
MC|Organel penghasil energi sel adalah...|Ribosom|Vakuola|Lisosom|Mitokondria|D|Mitokondria = penghasil energi
TF|Sel hewan memiliki dinding sel.|Salah|Dinding sel hanya pada tumbuhan
ES|Organel sel yang menjadi tempat fotosintesis adalah...|kloroplas|Kloroplas
## 2|early_mid|3|Bab 3: Gerak dan Gaya
MC|Gerak benda dengan kecepatan tetap disebut...|GLB|GLBB|Gerak melingkar|Gerak harmonik|A|GLB = gerak lurus beraturan
MC|Satuan gaya dalam SI adalah...|Joule|Newton|Watt|Pascal|B|Gaya: newton
MC|Mobil menempuh 100 km dalam 2 jam. Kecepatannya...|200 km/jam|20 km/jam|50 km/jam|102 km/jam|C|100 : 2 = 50 km/jam
MC|Gaya yang menarik benda ke pusat bumi disebut...|Gaya gesek|Gaya pegas|Gaya magnet|Gaya gravitasi|D|Gravitasi menarik ke pusat bumi
TF|Gaya gesek selalu searah dengan arah gerak benda.|Salah|Gaya gesek melawan arah gerak
ES|Sebutkan satuan SI untuk gaya!|newton;n|Newton
## 2|mid_late|4|Bab 4: Sistem Pencernaan
MC|Pencernaan makanan dimulai dari...|Mulut|Lambung|Usus halus|Usus besar|A|Pencernaan dimulai di mulut
MC|Enzim dalam air liur yang mencerna karbohidrat adalah...|Pepsin|Amilase (ptialin)|Lipase|Tripsin|B|Ptialin/amilase mencerna amilum
MC|Penyerapan sari makanan terutama terjadi di...|Lambung|Kerongkongan|Usus halus|Mulut|C|Sari makanan diserap usus halus
MC|Organ yang menyerap air dari sisa makanan adalah...|Lambung|Hati|Usus halus|Usus besar|D|Usus besar menyerap air
TF|Lambung menghasilkan asam klorida (HCl).|Benar|HCl membunuh kuman
ES|Di organ manakah sari makanan paling banyak diserap?|usus halus|Usus halus

# SMP|Bahasa Inggris SMP|standard
## 1|early_mid|1|Chapter 1: Greetings and Introductions
MC|"Good morning" is used in the...|Morning|Afternoon|Evening|Night|A|Good morning = pagi
MC|"How are you?" — The right answer is...|My name is Budi|I am fine, thank you|I am 12 years old|I live in Jakarta|B|Jawaban menanyakan kabar
MC|"Nice to meet you." — Reply:...|Goodbye|Thank you very much|Nice to meet you too|See you|C|Balasan perkenalan
MC|Which one is a farewell expression?|Hello|Good morning|How are you|See you later|D|See you later = salam perpisahan
TF|"Good night" is said when we meet someone in the morning.|Salah|Good night untuk malam/berpisah
ES|What do you say to someone in the afternoon (greeting)?|good afternoon|Good afternoon
## 1|mid_late|2|Chapter 2: Things Around Us
MC|We use a ... to write.|Pen|Plate|Chair|Spoon|A|Pen untuk menulis|IMG:/quiz/img/english_classroom.jpg
MC|The plural of "book" is...|Bookes|Books|Bookies|Book|B|book → books|IMG:/quiz/img/english_classroom.jpg
MC|"Kursi" in English is...|Table|Door|Chair|Window|C|Kursi = chair|IMG:/quiz/img/english_classroom.jpg
MC|There ... two cats under the table.|is|am|be|are|D|Plural memakai are
TF|"Window" means "jendela".|Benar|window = jendela
ES|What is the English word for "meja"?|table;desk|Table|IMG:/quiz/img/english_classroom.jpg
## 2|early_mid|3|Chapter 3: Daily Activities
MC|She ... to school every day.|goes|go|going|gone|A|Simple present orang ketiga: goes
MC|I usually ... breakfast at 6 a.m.|has|have|having|had|B|I + have
MC|They ... football every Sunday.|plays|playing|play|played|C|They + play
MC|He ... his teeth every morning.|brush|brushing|brushed|brushes|D|He + brushes
TF|"I goes to school" is a correct sentence.|Salah|Seharusnya I go to school
ES|Complete: My father ... (read) the newspaper every morning.|reads|reads
## 2|mid_late|4|Chapter 4: Describing People and Animals
MC|The opposite of "tall" is...|Short|Big|Long|Fat|A|tall >< short
MC|An elephant is very...|Small|Big|Thin|Short|B|Gajah sangat besar|IMG:/quiz/img/english_animals.jpg
MC|"Rambut keriting" in English is...|Straight hair|Long hair|Curly hair|Short hair|C|keriting = curly
MC|A giraffe has a long...|Tail|Ear|Leg only|Neck|D|Jerapah berleher panjang|IMG:/quiz/img/english_animals.jpg
TF|"Beautiful" is used to describe something nice to look at.|Benar|beautiful = indah/cantik
ES|What is the opposite of "fast"?|slow|Slow

# SMA|Kimia SMA|standard
## 1|early_mid|1|Bab 1: Struktur Atom
MC|Partikel penyusun atom yang bermuatan negatif adalah...|Elektron|Proton|Neutron|Nukleon|A|Elektron bermuatan negatif|IMG:/quiz/img/sma_struktur_atom.jpg
MC|Partikel bermuatan positif di dalam inti atom adalah...|Elektron|Proton|Neutron|Positron|B|Proton bermuatan positif|IMG:/quiz/img/sma_struktur_atom.jpg
MC|Nomor atom menunjukkan jumlah...|Neutron|Nukleon|Proton|Kulit atom|C|Nomor atom = jumlah proton
MC|Ilmuwan yang menemukan elektron adalah...|Dalton|Rutherford|Bohr|J.J. Thomson|D|Thomson menemukan elektron
TF|Neutron adalah partikel atom yang tidak bermuatan.|Benar|Neutron netral|IMG:/quiz/img/sma_struktur_atom.jpg
ES|Partikel atom yang tidak bermuatan disebut...|neutron|Neutron
## 1|mid_late|2|Bab 2: Sistem Periodik Unsur
MC|Unsur golongan VIIIA disebut...|Gas mulia|Alkali|Halogen|Alkali tanah|A|VIIIA = gas mulia
MC|Unsur golongan IA disebut...|Halogen|Alkali|Gas mulia|Transisi|B|IA = alkali
MC|Lambang unsur natrium adalah...|N|Nt|Na|No|C|Natrium = Na
MC|Contoh unsur halogen adalah...|Natrium|Kalium|Neon|Klorin|D|Klorin golongan VIIA
TF|Sistem periodik modern disusun berdasarkan kenaikan nomor atom.|Benar|Disusun menurut nomor atom (Moseley)
ES|Apa lambang unsur kalium?|k|K
## 2|early_mid|3|Bab 3: Ikatan Kimia
MC|Ikatan antara logam dan nonlogam umumnya adalah ikatan...|Ion|Kovalen|Logam|Hidrogen|A|Logam + nonlogam = ion
MC|Ikatan kovalen terjadi karena...|Serah terima elektron|Pemakaian bersama pasangan elektron|Gaya magnet|Tarikan inti|B|Kovalen = pemakaian bersama elektron
MC|Contoh senyawa ion adalah...|H2O|CH4|NaCl|CO2|C|NaCl adalah senyawa ion
MC|Jumlah elektron valensi atom yang stabil (oktet) adalah...|2|4|6|8|D|Oktet = 8 elektron
TF|Molekul H2O terbentuk melalui ikatan kovalen.|Benar|H dan O berbagi elektron
ES|Aturan atom stabil dengan 8 elektron valensi disebut aturan...|oktet|Oktet
## 2|mid_late|4|Bab 4: Stoikiometri
MC|Satu mol zat mengandung partikel sebanyak...|6,02 x 10^23|3,01 x 10^23|6,02 x 10^22|1,0 x 10^23|A|Bilangan Avogadro
MC|Massa molar H2O (Ar H = 1, O = 16) adalah...|17 g/mol|18 g/mol|16 g/mol|20 g/mol|B|2(1) + 16 = 18
MC|Volume 1 mol gas pada STP adalah...|11,2 L|24 L|22,4 L|44,8 L|C|STP: 22,4 L/mol
MC|Massa molar CO2 (Ar C = 12, O = 16) adalah...|28 g/mol|32 g/mol|40 g/mol|44 g/mol|D|12 + 2(16) = 44
TF|Hukum kekekalan massa dikemukakan oleh Lavoisier.|Benar|Lavoisier
ES|Berapa massa molar O2 jika Ar O = 16? (cukup tulis angka)|32;32 g/mol|32 g/mol

# SMA|Fisika SMA|standard
## 1|early_mid|1|Bab 1: Besaran, Satuan, dan Vektor
MC|Besaran yang memiliki nilai dan arah disebut...|Vektor|Skalar|Pokok|Turunan|A|Vektor punya arah
MC|Contoh besaran skalar adalah...|Gaya|Massa|Kecepatan|Percepatan|B|Massa tidak punya arah
MC|Dimensi kecepatan adalah...|[M][L]|[L][T]|[L][T]^-1|[M][T]^-2|C|v = m/s
MC|Satuan SI untuk energi adalah...|Watt|Newton|Pascal|Joule|D|Energi: joule
TF|Kecepatan termasuk besaran vektor.|Benar|Kecepatan memiliki arah
ES|Besaran yang hanya memiliki nilai tanpa arah disebut besaran...|skalar|Skalar
## 1|mid_late|2|Bab 2: Gerak Lurus
MC|Benda jatuh bebas mengalami gerak...|GLBB dipercepat|GLB|GLBB diperlambat|Melingkar|A|Dipercepat oleh gravitasi
MC|Percepatan adalah perubahan ... tiap satuan waktu.|Posisi|Kecepatan|Massa|Gaya|B|a = dv/dt
MC|Mobil dari diam dipercepat 2 m/s2 selama 5 s. Kecepatannya...|5 m/s|7 m/s|10 m/s|2,5 m/s|C|v = 2 x 5 = 10
MC|Satuan percepatan adalah...|m/s|m|s|m/s2|D|m/s2
TF|Pada GLB, percepatannya nol.|Benar|Kecepatan konstan
ES|Mobil bergerak 20 m/s selama 10 s. Berapa jarak tempuhnya dalam meter? (cukup angka)|200;200 m|200 m
## 2|early_mid|3|Bab 3: Hukum Newton
MC|Hukum I Newton disebut juga hukum...|Kelembaman (inersia)|Aksi-reaksi|Gravitasi|Kekekalan energi|A|Hukum inersia
MC|Rumus Hukum II Newton adalah...|F = m/a|F = m x a|F = a/m|F = m + a|B|F = ma|IMG:/quiz/img/sma_fisika_newton.jpg
MC|Gaya 10 N bekerja pada benda 2 kg. Percepatannya...|20 m/s2|12 m/s2|5 m/s2|8 m/s2|C|a = 10/2 = 5|IMG:/quiz/img/sma_fisika_newton.jpg
MC|Saat kita mendorong tembok, tembok mendorong balik. Ini contoh hukum Newton...|I|II|Gravitasi|III|D|Aksi = -reaksi
TF|Satuan gaya adalah newton (N).|Benar|1 N = 1 kg m/s2
ES|Hukum Newton yang membahas aksi-reaksi adalah hukum Newton ke...|3;tiga;III;ketiga|Hukum III
## 2|mid_late|4|Bab 4: Usaha dan Energi
MC|Usaha dirumuskan sebagai...|W = F x s|W = F/s|W = m x g|W = P x t^2|A|Usaha = gaya x perpindahan
MC|Energi yang dimiliki benda karena geraknya disebut energi...|Potensial|Kinetik|Kimia|Nuklir|B|Energi gerak = kinetik
MC|Gaya 20 N memindahkan benda sejauh 3 m. Usahanya...|23 J|17 J|60 J|6,7 J|C|20 x 3 = 60 J
MC|Energi potensial bergantung pada massa, gravitasi, dan...|Kecepatan|Waktu|Suhu|Ketinggian|D|Ep = mgh
TF|Energi tidak dapat diciptakan atau dimusnahkan.|Benar|Hukum kekekalan energi
ES|Energi yang dimiliki benda karena ketinggiannya disebut energi...|potensial|Energi potensial

# SMA|Matematika SMA|math_plain
## 1|early_mid|1|Bab 1: Eksponen dan Logaritma
MC|Nilai dari 2^5 adalah...|32|25|10|16|A|2x2x2x2x2 = 32
MC|Nilai dari log 100 (basis 10) adalah...|1|2|10|100|B|10^2 = 100
MC|Bentuk sederhana dari a^3 x a^2 adalah...|a^6|a^1|a^5|a^9|C|pangkat dijumlahkan
MC|Nilai dari 5^0 adalah...|0|5|-1|1|D|Bilangan pangkat 0 = 1
TF|Nilai dari 3^2 adalah 6.|Salah|3^2 = 9
ES|Berapa nilai 2 log 8 (logaritma 8 dengan basis 2)?|3|2^3 = 8
## 1|mid_late|2|Bab 2: Persamaan Kuadrat
MC|Akar-akar dari x^2 - 5x + 6 = 0 adalah...|2 dan 3|-2 dan -3|1 dan 6|-1 dan -6|A|(x-2)(x-3) = 0
MC|Diskriminan dari ax^2 + bx + c = 0 adalah...|b^2 + 4ac|b^2 - 4ac|4ac - b^2|b - 4ac|B|D = b^2 - 4ac
MC|Jika D < 0, maka persamaan kuadrat memiliki akar...|Real kembar|Real berbeda|Tidak real|Nol|C|D < 0 = akar imajiner
MC|Jumlah akar x^2 - 7x + 10 = 0 adalah...|-7|10|-10|7|D|x1 + x2 = -b/a = 7
TF|Persamaan x^2 - 4 = 0 memiliki akar 2 dan -2.|Benar|x^2 = 4
ES|Berapa hasil kali akar-akar persamaan x^2 - 7x + 10 = 0?|10|x1 . x2 = c/a = 10
## 2|early_mid|3|Bab 3: Trigonometri
MC|Nilai sin 30 derajat adalah...|0,5|1|0|0,866|A|sin 30 = 1/2|IMG:/quiz/img/sma_trigonometri.jpg
MC|Nilai cos 0 derajat adalah...|0|1|0,5|-1|B|cos 0 = 1
MC|Nilai tan 45 derajat adalah...|0|0,5|1|tidak terdefinisi|C|tan 45 = 1
MC|Pada segitiga siku-siku, sin = ...|samping/miring|depan/samping|samping/depan|depan/miring|D|sin = depan/miring|IMG:/quiz/img/sma_trigonometri.jpg
TF|Nilai sin 90 derajat adalah 1.|Benar|sin 90 = 1
ES|Berapakah nilai sin 30 derajat? (boleh pecahan atau desimal)|1/2;0,5|1/2|IMG:/quiz/img/sma_trigonometri.jpg
## 2|mid_late|4|Bab 4: Statistika
MC|Rata-rata dari 4, 6, 8 adalah...|6|5|7|8|A|18 : 3 = 6
MC|Nilai yang paling sering muncul disebut...|Median|Modus|Rata-rata|Jangkauan|B|Modus = paling sering
MC|Median dari 3, 7, 5, 9, 1 adalah...|3|7|5|9|C|Urutkan: 1,3,5,7,9 → 5
MC|Jangkauan dari 2, 8, 5, 10 adalah...|5|6|10|8|D|10 - 2 = 8
TF|Median adalah nilai tengah data yang sudah diurutkan.|Benar|Median = nilai tengah
ES|Berapa rata-rata dari 10, 20, dan 30?|20|60 : 3 = 20
""";
}
