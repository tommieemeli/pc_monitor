# PC Monitor

![PC Monitor](docs/screenshot.png)

**[Lataa uusin versio](https://github.com/tommieemeli/pc_monitor/releases/latest)**

Kevyt Windows-sovellus, joka näyttää yhdellä sivulla PC:n tärkeimmät anturit:

- **Prosessori**: lämpötila, kuorma, teho, kellotaajuus, jännitteet (Vcore/SoC/VID)
- **Näytönohjain**: lämpötilat (core + hot spot), kuorma, teho, VRAM, kellot, jännite
- **Jäähdytys**: pumppu, nesteen lämpötila, virtaus, kaikki tuulettimet (rpm) ja niiden
  ohjausarvo (PWM/DC %) sekä tila (*auto* = BIOS-käyrä, *manuaali* = ohjelmallinen)
- **Muisti**: käyttö, vapaa muisti, virtuaalimuisti, muistikampojen lämmöt, DRAM-jännite
- **Emolevy**: kaikki anturipiirin lämpötilat ja jännitteet (+12 V, +5 V, +3,3 V …)
- **Levyt**: lämpötila ja täyttöaste

Anturit luetaan [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor)-kirjastolla
kerran sekunnissa taustasäikeessä. Pienennettynä sovellus ei lue antureita lainkaan.

## Vaatimukset

1. **.NET 9 Desktop Runtime** (x64)
2. **PawnIO-ajuri** – tarvitaan CPU-lämpöihin sekä emolevyn tuulettimiin ja jännitteisiin.
   Asennus: <https://pawnio.eu> tai `winget install namazso.PawnIO`
3. **Järjestelmänvalvojan oikeudet** – sovellus pyytää ne itse käynnistyessään (UAC).

Ilman näitä sovellus toimii rajoitetusti (näytönohjain ja muistin käyttö näkyvät) ja
ilmoittaa puutteista ikkunan yläosassa.

## Käyttö

- Emolevyn tuuletinliittimet ovat usein nimeltään "Fan #1", "Fan #2" …
  **Tuplaklikkaa nimeä** ja anna oma nimi (esim. *Pumppu*, *Etutuulettimet*).
  Jos nimessä on sana *pumppu* tai *pump*, se näytetään vesijäähdytyksen kohdalla.
  Nimet tallentuvat tiedostoon `%AppData%\PcMonitor\labels.json`.
- Käyttämättömät tuuletinliittimet (ei koskaan pyörinyt) piilotetaan automaattisesti.
- Värit: vihreä = normaali, keltainen = lämmin, punainen = kuuma.

## Kääntäminen

```powershell
dotnet build -c Release src\PcMonitor
# yksi exe-tiedosto kansioon publish\
dotnet publish src\PcMonitor -c Release -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

`PcMonitor.exe --snapshot kuva.png` tallentaa yhden kuvakaappauksen ja sulkeutuu (testausta varten).
