# A16 Fan Kontrol

**Gigabyte GAMING A16** için küçük bir fan ve klavye ışığı programı. GiMATE veya Gigabyte Control Center olmadan çalışır.

**[Son sürümü indir](https://github.com/HyperStrafee/a16-fan-control/releases/latest)** · [English](README.md)

![Ekran görüntüsü](docs/screenshot-tr.png)

*Görseldeki değerler örnektir.*

## Neler yapar

- Dört fan modu: Sessiz, Normal, Oyun ve Maksimum (iki fan da %100)
- CPU ve GPU sıcaklığını, fan devrini, GPU'nun çektiği gücü ve güç limitini gösterir
- Seçtiğin modu hatırlar, açılışta ve uykudan dönünce yeniden uygular
- İstersen Windows ile birlikte tepside başlar
- Klavye ışığı: sabit, nefes, dalga, kapalı; renk ve parlaklık ayarı

| Mod | Fanlar | GPU güç limiti* |
|---|---|---|
| Sessiz | BIOS yönetir, en sessiz | 50 W |
| Normal | BIOS yönetir | 50 W |
| Oyun (varsayılan) | BIOS yönetir, daha agresif | 85 W |
| Maksimum | İki fan da sürekli tam hız | 85 W |

\* RTX 5060'lı A16 CVH üzerinde ölçüldü.

## Neler yapamaz

**Özel fan eğrisi, %50 veya %70 gibi ara hızlar ve CPU/GPU fanına ayrı hız vermek yok.** Denenen modelde hangi hız değeri yazılırsa yazılsın fanlar %100'e çıkıyor.

## Desteklenen laptoplar

| Model | Durum |
|---|---|
| GAMING A16 CVH (Intel, RTX 5060) | Denendi |
| Diğer Gigabyte laptoplar | Denenmedi. Program uyarı gösterir ve onay almadan hiçbir şey yapmaz |
| Diğer markalar | Program açılmaz |

Başka bir modelde denersen çalışıp çalışmadığını [buradan bildir](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose).

> [!WARNING]
> Bu program laptopun BIOS'una fan komutu gönderir. Denenmemiş modellerde komutlar işe yaramayabilir veya farklı davranabilir. İlk kullanımda sıcaklıkları ve devirleri izle. Bir fan durursa veya laptop aşırı ısınırsa programı kapatıp laptopu yeniden başlat. Sorumluluk kullanana aittir.

## Kurulum

1. [Sürümler](https://github.com/HyperStrafee/a16-fan-control/releases/latest) sayfasından `A16FanControl.zip` dosyasını indir ve kalıcı bir klasöre çıkar, örneğin `C:\Program Files\A16FanControl`.
2. GiMATE veya Control Center'ı kapat ya da oradaki fan kontrolünü devre dışı bırak. İkisi birden çalışırsa son yapılan ayar geçerli olur.
3. `A16FanControl.exe` dosyasını çalıştır ve yönetici iznini onayla.

64 bit Windows 10 veya 11 gerekir. GPU güç göstergesi için NVIDIA sürücüsü de kurulu olmalı.

**Windows SmartScreen uyarısı çıkabilir**, çünkü programın dijital imzası yok. Kaynak kodu burada; okuyabilir ve kendin derleyebilirsin.

**Neden yönetici izni?** Windows, fanları yöneten BIOS arayüzünü yalnızca yöneticilere açar. Program internete bağlanmaz.

## Bilmen gerekenler

- Program kapanınca, laptop uykuya girince veya kapanınca fanlar Oyun moduna (BIOS kontrolü) döner.
- "Windows açılınca başlat" açıkken exe'yi taşırsan bu ayarı kapatıp yeniden aç.
- Dil Windows'a göre seçilir. Değiştirmek için `%APPDATA%\FanKontrol\settings.txt` dosyasına `lang=en` veya `lang=tr` ekle.

## Çalışmazsa

Programın klasöründe şu komutu çalıştır. Yalnızca bilgi okur ve `C:\A16FanControl_report.txt` dosyasına yazar:

```
A16FanControl.exe /report
```

Bu dosyayı [sorun bildirimine](https://github.com/HyperStrafee/a16-fan-control/issues/new/choose) ekle.

## Lisans

[MIT](LICENSE). Resmî olmayan bir projedir, GIGABYTE ile bağlantısı yoktur.
