# A16 Kontrol

**Gigabyte GAMING A16** için resmi olmayan kontrol programı: fan modları, işlemci güç sınırları, ekran kartı hızları ve klavye ışığı. GiMATE veya Gigabyte Control Center olmadan çalışır.

**[Son sürümü indir](https://github.com/HyperStrafee/a16-fan-control/releases/latest)** · [English](README.md)

![Ana sayfa](docs/screenshot-tr.png)

*Görsellerdeki değerler örnektir.*

## İki oyun profili

| Profil | Hangi oyunlar | Ne yapar |
|---|---|---|
| **Ekran kartı oyunu** | Ekran kartını zorlayan oyunlar | Her şey Gigabyte'ın ayarladığı gibi, tam ekran kartı gücü |
| **İşlemci oyunu** | Fortnite gibi, işlemcinin sınırladığı oyunlar | 25 W işlemci sınırına karşı çalışır, fanlar %100 |

### 25 W sorunu

A16 CVH'de ekran kartı çalışmaya başlayınca işlemci 75 °C'de bile yaklaşık 25 W'a ve 2,0 GHz'e düşüyor. Yalnızca PL1 ve PL2'yi değiştiren programlar işe yaramıyor, çünkü bunu üç ayrı şey yapıyor:

1. Control Center, ekran kartı çalışınca 25 W sınırı yazıyor.
2. NVIDIA Dynamic Boost yaklaşık 100 W'ı iki çip arasında paylaştırıyor, işlemciye 25 W kadar kalıyor.
3. Gömülü denetleyici (EC) ayrıca kesiyor: iki çip birlikte çok güç çekince yaklaşık 25 W'a, yavaş ısınan kasa algılayıcısı 63 °C civarına varınca da ekran kartı az çalışsa bile yaklaşık 45 W'a. Tam kuralı bilinmiyor, ölçümler bunu gösteriyor.

İşlemci profili Control Center'ı kapatır, Dynamic Boost'u BIOS'tan kapatır, üçüncü kesmeyi de önlemeye çalışır: adaptördeyken işlemci sınırı 55 W'ın altına inmez, iki çip çok güç çekerse ekran kartı yavaşlatılır. A16 CVH'de (i7-13620H, RTX 5060) yapay yükle ölçüldü:

| Yük | Önce | İşlemci profiliyle |
|---|---|---|
| İşlemci tam, ekran kartı yaklaşık 20 W | 24 W, 2,0 GHz | Önce 82 W, sonra 53-57 W, 3,55 GHz |
| Oyun benzeri, iki çip de çalışıyor (75 sn) | ölçülmedi | En az 51 W, 4,2-4,5 GHz, ekran kartı yaklaşık 33 W |
| İkisi de tam | 24 W, 2,0 GHz | Yaklaşık 56 W, ama kesme 65 saniyede yine iki kez geldi |

Bedeli: ekran kartı 85 W yerine en çok 70 W çeker, ikisi de çalışırken daha da yavaşlatılır (testte yaklaşık 30 W). Ekran kartını zorlayan oyunlarda öbür profili kullan. Üçüncü kesme kaldırılamıyor, yalnızca önleniyor, yani kısa süre yine görülebilir.

## Başka neler yapar

- Dört fan modu: Sessiz, Normal, Oyun ve Maksimum. Fanlar %100'den geri düşerse tam hızı yeniden ister.
- İşlemci: PL1, PL2, süre, ısı freni sıcaklığı ve kısa sıcaklık sıçramalarını yok sayan mod
- Ekran kartı: çekirdek ve bellek hızı farkı, en yüksek hız. Laptopu donduran ayar sonraki açılışta kaldırılır.
- Windows'un normalde gizlediği işlemci ayarları ve pil şarj sınırı
- Klavye ışığı: sabit, nefes, dalga, kapalı
- Canlı grafikler ve işlemciyi o an neyin sınırladığını söyleyen satır

![İşlemci sayfası](docs/processor-tr.png)

## Neler yapamaz

- **Özel fan eğrisi, %50 veya %70 gibi ara hızlar ve iki fana ayrı hız yok.** Denenen modelde hangi değer yazılırsa yazılsın fanlar %100'e çıkıyor.
- Voltaj düşürme ve daha yüksek ekran kartı güç sınırı, denenen BIOS'ta (FB06) kilitli.

## Desteklenen laptoplar

| Model | Durum |
|---|---|
| GAMING A16 CVH (i7-13620H, RTX 5060) | Denendi |
| Diğer Intel GAMING A16 modelleri, örneğin CMH | Fan modları açılıyor, hepsi doğrulanmadı. İşlemci profili denenmedi, önce sorar |
| Diğer Gigabyte laptoplar | Denenmedi. Program onay almadan hiçbir şey yapmaz |
| Diğer markalar | Program açılmaz |

Başka bir modelde denersen çalışıp çalışmadığını [buradan bildir](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose).

> [!WARNING]
> Bu program fan, güç ve hız ayarlarını değiştirir. İşlemci profili laptopu daha sıcak ve daha sesli yapar. İlk kullanımda sıcaklıkları ve devirleri izle. Bir fan durursa veya laptop aşırı ısınırsa programı kapatıp laptopu yeniden başlat. Sorumluluk kullanana aittir.

> [!NOTE]
> **Hile koruması:** program hiçbir oyuna dokunmaz, ama PawnIO donanıma erişen bir sürücüdür. Hile koruma yazılımlarıyla denenmedi. Bir oyun uyarı verirse programı kapat ve PawnIO'yu kaldır.

## Kurulum

1. [Sürümler](https://github.com/HyperStrafee/a16-fan-control/releases/latest) sayfasından `A16Control.zip` dosyasını indir ve kalıcı bir klasöre çıkar.
2. İşlemci sayfası ve işlemci profili için ücretsiz ve imzalı [PawnIO](https://pawnio.eu/) sürücüsünü kur. Fan modları, klavye ışığı ve ekran kartı hızları onsuz da çalışır.
3. GiMATE veya Control Center'ı kapat. İkisi birden çalışırsa son yapılan ayar geçerli olur.
4. `A16FanControl.exe` dosyasını çalıştır ve yönetici iznini onayla.

64 bit Windows 10 veya 11, ekran kartı sayfası için de NVIDIA sürücüsü gerekir.

**Windows SmartScreen uyarısı çıkabilir**, çünkü programın dijital imzası yok. Kaynak kodu burada; okuyabilir ve kendin derleyebilirsin.

**Neden yönetici izni?** Windows, BIOS arayüzünü ve PawnIO sürücüsünü yalnızca yöneticilere açar. Program internete bağlanmaz.

## Bilmen gerekenler

- Program kapanınca, laptop uykuya girince veya kapanınca fabrika güç sınırları geri gelir, fanlar Oyun moduna döner.
- İşlemci profili Control Center'ın Windows ile başlamasını da kapatır. Ekran kartı profilini seçince yeniden açılır.
- "Windows açılınca başlat" açıkken exe'yi taşırsan bu ayarı kapatıp yeniden aç.
- Dil Windows'a göre seçilir. Değiştirmek için `%APPDATA%\FanKontrol\settings.txt` dosyasına `lang=en` veya `lang=tr` ekle.

## Çalışmazsa

Programın klasöründe şu komutu çalıştır. Yalnızca bilgi okur ve `C:\A16FanControl_report.txt` dosyasına yazar:

```
A16FanControl.exe /report
```

Bu dosyayı bir [sorun kaydına](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose) ekle.

## Kaldırma

Ekran kartı profilini seç, "Windows açılınca başlat"ı kapat, programı kapat, klasörünü ve `%APPDATA%\FanKontrol` klasörünü sil. PawnIO, Windows Ayarlar'dan diğer programlar gibi kaldırılır.

## Kaynaktan derleme

`build.bat` dosyasını çalıştır. Windows ile gelen C# derleyicisini kullanır, bir şey kurmak gerekmez. Sonuç: `dist\A16FanControl.exe`.

Nasıl çalıştığı [İngilizce sayfada](README.md#how-it-works) anlatılıyor.

## Lisans

[MIT](LICENSE). `src/modules` içindeki dosyalar, namazso'nun [PawnIO.Modules 0.2.12](https://github.com/namazso/PawnIO.Modules/tree/0.2.12) yayınından değiştirilmeden alındı, lisansı [LGPL 2.1](src/modules/COPYING.LGPL-2.1.txt).

Bu proje resmi değildir, GIGABYTE ile bağlantısı yoktur.
