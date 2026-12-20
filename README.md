# KenForge
**Emulator FPS Boost Console — by Kenzuper**

Aplikasi Windows native (C# / WPF) untuk mengoptimalkan emulator Android
(BlueStacks, LDPlayer, MEmu, Nox, GameLoop, MuMu, MSI App Player).

## Fitur
- Deteksi emulator otomatis + monitor CPU / RAM live
- Power plan High Performance
- Prioritas proses emulator = High
- BlueStacks 5: ubah batas FPS di `bluestacks.conf` (backup otomatis)
- Tombol RESTORE mengembalikan semua perubahan

## Build jadi .exe (tanpa install apa pun di PC)
1. Upload semua isi folder ini ke repo GitHub baru (branch `main`).
2. Buka tab **Actions** → tunggu "Build KenForge" selesai (±2 menit).
3. Buka run tersebut → bagian **Artifacts** → unduh `KenForge-win-x64` → `KenForge.exe`.

Untuk rilis resmi: buat tag `v1.0.0`, exe otomatis masuk ke halaman **Releases**.

## Build lokal
Install .NET 8 SDK, lalu:
```
dotnet publish KenForge.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

Catatan: KenForge tidak memalsukan angka FPS dan tidak meng-inject apa pun
ke emulator. Hasil nyata tergantung hardware.
