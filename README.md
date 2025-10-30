# ChatBox

Basit bir Windows Forms tabanlý TCP sohbet uygulamasýdýr. Proje, ayný makinada veya að üzerinde çalýþan çoklu istemci destekli bir sunucu (`SimpleServer`) ve istemci (`SimpleClient`) içerir.

Özellikler
- Sunucu ve istemci ayný uygulamada bulunabilir.
- Çoklu istemci desteði (TCP).
- Basit kullanýcý adý yönetimi; istemci baðlandýðýnda adýný sunucuya bildirir ve diðer istemciler listesini günceller.
- Mesajlar UTF-8 olarak gönderilir ve satýr sonu (`\n`) ile ayrýlýr.

Gereksinimler
- Windows
- .NET Framework 4.7.2
- Visual Studio (tercihen 2017 veya daha yeni)

Çalýþtýrma
1. `ChatBox.sln` dosyasýný Visual Studio ile açýn.
2. Projeyi derleyin ve çalýþtýrýn.
3. Sunucu baþlatmak için uygulamada port girip ilgili düðmeye týklayýn (ör. `Start Server`).
4. Ýstemci olarak baðlanmak için sunucunun IP adresi ve port numarasýný girin, ardýndan `Connect` düðmesine basýn.
5. Ýlk çalýþtýrmada kullanýcý adý istenecektir; kaydedilen isim `%APPDATA%\\ChatBox\\username.txt` dosyasýna yazýlýr.

Protokol (kýsa)
- Mesajlar UTF-8 olarak gönderilir ve `\n` ile sonlandýrýlýr.
- Mesaj formatý normalde: `id|name|message`.
- Özel tokenlar:
  - `__join__` — istemci ilk baðlandýðýnda adýný bildirmek için gönderir.
  - `__clientinfo__|id|name|endpoint` — sunucudan yeni/var olan istemci bilgisi bildirimi.
  - `__clientleft__|id|endpoint` — istemci ayrýldýðýnda gönderilen bildirim.

Ana kaynak dosyalarý
- `Form1.cs` — Kullanýcý arayüzü ve uygulama mantýðý (baþlatma, butonlar, listeler).
- `Server.cs` — `SimpleServer` sýnýfý: TCP listener, istemci yönetimi, yayýn (broadcast).
- `Client.cs` — `SimpleClient` sýnýfý: baðlanma, alma, gönderme ve protokol iþlemleri.
- `Program.cs` — Uygulamanýn giriþ noktasý.

Notlar
- Bu proje eðitim/deneme amaçlýdýr. Üretim kullanýmý için güvenlik, hata yönetimi ve performans iyileþtirmeleri yapýlmalýdýr.

Lisans
- Bu proje MIT lisansý altýnda daðýtýlmaktadýr. Detaylar `LICENSE` dosyasýnda bulunmaktadýr.