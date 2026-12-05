# ParkSpot

Parkavimo vietų rezervavimo sistema kelioms organizacijoms. Šis README apima galutinio III etapo paleidimą, architektūros aprašymą, etapų palyginimą, testus ir patikimumo įrodymus. Pradinis planas: [I etapo dokumentas](docs/phase-1.md).


## I, II ir III etapų palyginimas

I etapas buvo projektavimo planas, II – veikiantis prototipas. II etapo stulpelyje aprašoma jo pabaigos versija; kūrimo metu technologijos buvo keičiamos.

| Sritis | I etapo planas | II etapo rezultatas | III etapo pakeitimas ir priežastis |
| --- | --- | --- | --- |
| Rezervavimas | Laikotarpio patikra, konfliktai ir transakcijos | Veikiantis rezervavimas ir atšaukimas | Pridėta organizacijos trukmės riba ir aikštelės išimtis. Pagrindinis modulis pritaiko kliento nustatymus. |
| DB | MySQL | Kūrimo metu MySQL pakeista į SQLite dėl paprasto vietinio paleidimo | Grįžta prie MySQL 8.4 / InnoDB dėl vienalaikio rezervavimo ir mažesnio blokavimo tarp nepriklausomų naudotojų. |
| Duomenų prieiga | EF Core | Pereita prie parametrizuoto SQL, Dapper ir RawSqlCommand | Išlaikytas SQL, kad aiškiai matytųsi klientų filtrai, užklausos ir eilučių užraktai. SQL ir schemos pakeitimus prižiūrime patys. |
| Sąsaja | Web aplikacija, galimai React; planas galėjo būti supaprastintas | HTML, CSS, JavaScript ir paprastas numeruotų vietų rodymas | React ir SVG: 2D planas, vietų perkėlimas, pasukimas, grupinis pasirinkimas, lygiavimas, tarpai ir įvažiavimo / išvažiavimo rodyklės. |
| Rezervavimo eiga | Pirmiausia laikotarpis, tada vieta | Pasirenkama vieta ir rezervavimo laikas | Vairuotojas pirmiausia renkasi vietą plane, tada mato jos kalendorių ir pasirenka laiką. |
| Paskyros | Vairuotojas ir valdytojas | Registracija, prisijungimas, rolės ir klientų izoliacija įgyvendinti jau II etape | Šios savybės išlaikytos ir papildytos izoliuotais kliento nustatymais. Vairuotojo paskyra bendra visoms organizacijoms. |
| Paleidimas | Planuota API ir DB | Vietinis .NET paleidimas; DB paruošimas priklausė nuo naudojamos technologijos | Docker Compose paleidžia programą ir MySQL viena komanda. Konfigūracija perduodama aplinkos kintamaisiais. |
| Kokybė | Patikimumas: dvi konfliktuojančios užklausos → viena rezervacija | 3 modulio testai ir 1 izoliacijos testas | Išliko 4 testai; API testas papildytas konkurentiškumo, rolių, nustatymų ir plano patikromis. Pasirenkamas matavimų režimas atlieka 210 užklausų. |

I etapo patikimumo atributas nepakeistas. Transakcijos ir užraktai atitinka pradinį planą; jų veikimą pagrindžia bandymai. I etape svarstyti QR kodai ir vietų tipai šioje versijoje neįgyvendinti. Mokėjimai, jutikliai ir realus šlagbaumas nepatenka į įgyvendintą apimtį.

### SQLite → MySQL: rezervavimo problema ir sprendimas

Migracijos priežastis – vienalaikio rezervavimo organizavimo problema. SQLite vienu metu leidžia tik vieną rašančią transakciją visoje bazėje, todėl ir nepriklausomų vairuotojų rezervacijos skirtingoms vietoms gali laukti bendro rašymo užrakto. Tai nėra teiginys, kad SQLite neužtikrina atomarumo ar kad buvo nustatytas dvigubos rezervacijos incidentas.

MySQL / InnoDB leidžia užrakinti konkrečią vietos ir vairuotojo eilutę. Konfliktuojančios operacijos palaukia, o nepriklausomos gali vykti tuo pačiu metu. Docker Compose kartu išsprendžia atskiro MySQL diegimo ir paruošimo nepatogumą.

Tai technologijos migracija, ne automatinis duomenų perkėlimas: seno SQLite failo duomenys neimportuojami. Vienodomis sąlygomis vykdyto SQLite ir MySQL našumo palyginimo neatlikome, todėl migracijos pagreitėjimo procento nenurodome.

## Galutinės sistemos architektūra

Sistema yra vienas ASP.NET Core serverio projektas su atskirtomis atsakomybėmis ir React klientu, ne mikroservisų sistema. React failus pateikia tas pats serveris kaip API.

```mermaid
flowchart TD
    UI["Naršyklė: React, SVG planas, kalendorius"] -->|"HTTP / JSON + slapukas"| API["Kontroleriai: Processors"]
    Auth["Autentifikacija, rolės, CurrentActor"] --> API
    API --> Handlers["MediatR handleriai"]
    Handlers --> Services["Servisai: veiksmų eiga"]
    Services --> Rules["ReservationRules / LayoutRules"]
    Services --> Repos["Repozitorijos: SQL, klientų filtrai, užraktai"]
    Repos --> Dapper["IDbRepository / Dapper"]
    Dapper --> MySQL[("MySQL 8.4 / InnoDB")]
```

Compose konteineriai: web – API ir React failai, db – MySQL. tests ir test-db naudojami atskiram testavimui. mysql-data tome saugomi duomenys, auth-keys – slapukų apsaugos raktai.

### Rezervacija nuo įvesties iki rezultato

Pavyzdys: vairuotojas prašo 180 min. rezervacijos, organizacijos riba yra 120 min., atskira aikštelės riba nenustatyta.

1. React siunčia POST /api/reservations su parkingSpotId, start ir end. Tapatybė nustatoma iš autentifikacijos slapuko, ne iš kliento pateikto UserId.
2. Serveris tikrina rolę, CurrentActor pateikia patvirtintą naudotojo kontekstą.
3. Kontroleris siunčia CreateReservationCommandRequest per MediatR į [CreateReservationCommandHandler](src/ParkSpot.Web/Handlers/Reservations/CreateReservationCommandHandler.cs), šis kviečia ReservationService.
4. Patikrinamas laikotarpis, pradedama READ COMMITTED transakcija, užrakinama vietos eilutė. Patikrinamas vietos prieinamumas ir užrakinama vairuotojo eilutė.
5. GetMaxReservationMinutesAsync gauna COALESCE(aikštelės riba, organizacijos riba). ReservationRules.ValidateMaximumDuration atmeta 180 min. prašymą su 409; rezervacija neįrašoma, transakcija neatlieka COMMIT.
6. Administratoriui nustačius tos aikštelės ribą 240 min., trukmės patikra tokį prašymą praleidžia. Toliau tikrinami vietos ir vairuotojo persidengimai. Jei visos sąlygos tenkinamos, įrašoma Created rezervacija, atliekamas COMMIT ir grąžinamas 201.

Taip pagrindinis modulis panaudoja III etapo kliento nustatymą. Kitų organizacijų taisyklės nesikeičia.

### Klientai ir API būsena

Klientas yra organizacija. Administratorius priklauso organizacijai; aikštelės, vietos ir rezervacijos turi organizacijos priklausomybę. Vairuotojo paskyra bendra platformai, todėl Users neturi OrganizationId.

| Veiksmas | Vairuotojas | Administratorius |
| --- | --- | --- |
| Aikštelių ir užimtumo peržiūra | Visų organizacijų | Savo organizacijos |
| Rezervacijos kūrimas | Leidžiama | Draudžiama |
| Rezervacijos skaitymas ir atšaukimas | Tik savo | Tik savo organizacijos |
| Plano ir nustatymų keitimas | 403 | Tik savo organizacijos; svetimas ID → 404 |

Viešas aikštelės užimtumas vairuotojams yra sąmoninga produkto taisyklė. Kalendorius neatskleidžia svetimo vairuotojo ar rezervacijos ID. Svetimo identifikatoriaus įrašymas į užklausą nesuteikia teisės keisti kitos organizacijos duomenis.

Kiekvienoje užklausoje pateikiamas apsaugotas autentifikacijos slapukas; serveris atkuria tapatybę ir duomenis skaito iš MySQL. Ankstesnės užklausos sesija proceso atmintyje nereikalinga. Scoped repozitorijos laikoma transakcija galioja tik dabartinei užklausai, ne naudotojo sesijai. Data Protection raktai išsaugomi tome, todėl konteinerio perkūrimas savaime nepraranda slapukų tikrinimo raktų.

## Įrankiai ir paleidimas

Reikia veikiančio Docker Desktop su Linux konteineriais ir Docker Compose v2 arba naujesniu. Tikrinta su Docker 29.4.0 ir Compose 5.1.2. Pirmam paleidimui reikia interneto atvaizdams, npm ir NuGet paketams atsisiųsti. Vietinių MySQL, .NET SDK ir PowerShell skriptų konteinerių paleidimui nereikia.

1. Atsidarykite terminalą projekto aplanke, kuriame yra `compose.yaml`.
2. Nukopijuokite `.env.example` į `.env` (galima per failų naršyklę; Windows Command Prompt: `copy .env.example .env`).
3. Pavyzdiniai slaptažodžiai skirti tik vietinei demonstracijai. Savo slaptažodžiams naudokite raides ir skaičius, kad nereikėtų jungimosi eilutės specialių simbolių kodavimo. `.env` nekeliamas į Git.
4. Paleiskite:

```text
docker compose up --build
```

Atidarykite http://localhost:5091. Compose palaukia MySQL pasiruošimo, o programa automatiškai sukuria trūkstamas lenteles pagal `Database/schema.sql`. Paskyras ir aikšteles susikuriate per sąsają. Iš anksto užpildytų duomenų nėra.

Paleisti fone: `docker compose up --build -d`. Sustabdyti: `docker compose down`. Duomenys lieka `mysql-data` tome, slapukų apsaugos raktai – `auth-keys` tome. **Nenaudokite `down -v`, jei norite išsaugoti duomenis: ši parinktis pašalina tomus.**

## Konfigūracija ir duomenys

`compose.yaml` perduoda programai aplinkos kintamuosius `ConnectionStrings__ParkSpot`, `ASPNETCORE_ENVIRONMENT` ir `DataProtection__KeysPath`. MySQL gauna `MYSQL_DATABASE`, `MYSQL_USER` ir slaptažodžius iš `.env`. Programos konteineryje DB adresas yra `db:3306`; kompiuteryje – `127.0.0.1:3308`. `WEB_PORT` ir `MYSQL_PORT` galima pakeisti `.env`, jei prievadai užimti.

Pakeitus `.env` slaptažodį jau sukurtos MySQL paskyros slaptažodis automatiškai nepasikeičia: jį reikia pakeisti ir MySQL. Inicializavimo kintamieji paskyras kuria tik tuščiame DB tome.

`Database/schema.sql` įtrauktas į programą. `CREATE TABLE IF NOT EXISTS` išsaugo esamas lenteles, tačiau nėra esamos schemos migravimo mechanizmas: bendriems lentelių pakeitimams reikia atskiro SQL pakeitimo. DatabaseInitializer prideda projekte numatytus trūkstamus trukmės ribų, plano versijos, rodyklių, vietų padėties ir pašalinimo laukus. Tai konkretūs schemos atnaujinimai, išsaugant esamus duomenis.

Ankstesnis SQLite `parkspot.db` failas neliečiamas. Jo duomenys į MySQL automatiškai neperkeliami. Naujas Compose paleidimas naudoja atskirą MySQL bazę.

### Visual Studio

Reikia .NET SDK 10.0, .NET 10 palaikančios Visual Studio ir Node.js 24 LTS (su npm).

1. Paruoškite `.env`, kaip aprašyta aukščiau.
2. Paleiskite tik DB: `docker compose up -d db`.
3. Nukopijuokite `src/ParkSpot.Web/appsettings.Local.example.json` į `appsettings.Local.json` tame pačiame aplanke. Nurodykite savo `MYSQL_PASSWORD` ir `MYSQL_PORT`.
4. Projekto aplanke pirmą kartą vykdykite `npm --prefix client ci`, tada `npm --prefix client run build`. Pakeitę React kodą pakartokite build komandą.
5. Atidarykite `ParkSpot.slnx`, pasirinkite `ParkSpot.Web` ir `http` profilį, paleiskite F5. Jei programos konteineris jau naudoja tą patį prievadą, pirmiausia `docker compose stop web`.

Terminalo alternatyva: `dotnet run --project src/ParkSpot.Web --launch-profile http`. `appsettings.Local.json` nekeliamas į Git.

## Įgyvendintos funkcijos ir taisyklės

- Vairuotojo bei administratoriaus registracija, prisijungimas ir atsijungimas. Nuorodos į kitą prisijungimo puslapį rodomos tik neprisijungus.
- Aikštelės pateikiamos kortelėmis. Paspaudus atidaromas bendro dydžio 2D planas. Vairuotojas mato visas nepašalintas vietas su dabartiniu užimtumu; pasirinkęs vietą mato jos dienos kalendorių.
- Pasirinkus vietą įvedama rezervacijos pradžios ir pabaigos data bei laikas. Serveris tikrina aikštelės / organizacijos trukmės ribą. Ankstesnis rezervavimo nuo dabar API taip pat išlieka.
- Tikrinamas visas laikotarpis: dabar laisva vieta gali netikti ilgesnei rezervacijai, jei vėliau ji jau rezervuota.
- Persidengimas: `esama.Pradžia < nauja.Pabaiga && nauja.Pradžia < esama.Pabaiga`. Gretimi intervalai, pvz., 18:00–20:00 ir 20:00–21:00, nekonfliktuoja.
- Vairuotojas toje pačioje aikštelėje negali turėti kelių persidengiančių neatšauktų rezervacijų. Kitoje aikštelėje ar kitu metu rezervuoti galima.
- Uždaryta vieta nepriima naujų rezervacijų. Ankstesnės lieka galioti.
- Atšaukiant įrašoma nauja `Cancelled` eilutė su tuo pačiu `ReservationId`, išsaugant `Created` eilutę. Pasibaigus laikui papildomas įrašas nekuriamas; pasibaigusios rezervacijos atšaukti negalima.
- Vairuotojas mato savo rezervacijas, administratorius — savo organizacijos rezervacijas. Rezervacijos ID sąsajoje rodomas tik administratoriui.
- Redaktoriuje vienu veiksmu pridedama 1–100 vietų, iš viso plane leidžiama iki 640. Senasis kiekio pridėjimo API leidžia 1–500 ir taip pat naudojasi nauju plano saugojimu. Formatą sudaro `A0` ir bent dviejų skaitmenų numeris: A001, A010, A0100. Numeracija tęsiama toje pačioje aikštelėje.
- Laikas saugomas UTC, sąsajoje rodomas naršyklės vietos laiku. Naudojama laiko juosta nurodyta rezervavimo formoje. Pradžia negali būti praeityje.

## Automatiniai testai

Visus keturis testus paleiskite viena komanda:

```text
docker compose --profile tests run --build --rm tests
```

Testams naudojamas atskiras `test-db` konteineris, o API testas sukuria unikalią laikiną bazę ir baigęs ją pašalina. Programos `parkspot` bazė neliečiama. `TestDatabaseData` užpildo tik testų bazę dviem organizacijomis ir jų duomenimis. Rezultatai rodomi terminale: turi būti **4 praėję, 0 nepraėjusių, 0 praleistų**. Testų DB galima sustabdyti su `docker compose --profile tests stop test-db`.

| Testas | Tikrinama |
| --- | --- |
| `Free_spot_creates_exact_requested_reservation` | Sukurtos rezervacijos konkretūs duomenys. |
| `Overlapping_reservation_is_rejected_without_another_row` | Persidengiantis laikotarpis atmetamas su 409, papildomo įrašo nėra. |
| `Invalid_duration_is_rejected` | Nulinė trukmė atmetama su 400. |
| `Organization_isolation_blocks_read_cancel_and_spot_changes` | Organizacijų izoliacija, registracija, lygiagretus rezervavimas, nepriklausomų vietų užraktai, to paties vairuotojo konfliktas, organizacijos ribos ir aikštelės išimtys, jų izoliacija, rolių apribojimai, atšaukimas, pakartotinis schemos inicializavimas, planų redagavimas, pasenusi versija, kalendoriaus privatumas ir vienalaikis šalinimas / rezervavimas. |

Paleidus vietinį `dotnet test` arba Visual Studio Run All Tests be `PARKSPOT_TEST_MYSQL`, veikia 3 vienetiniai testai, o API testas praleidžiamas su paleidimo instrukcija. Visam patikrinimui naudokite Compose komandą. Rankiniu būdu nustatant `PARKSPOT_TEST_MYSQL` reikia atskiro testų serverio ir paskyros, galinčios kurti bei šalinti testų bazes.

## Patikimumo bandymo rezultatai

I etapo tikslas: iš dviejų konfliktuojančių rezervacijų tai pačiai vietai ir laikotarpiui turi būti išsaugota tik viena. III etape tikslas nepakeistas. Papildomai tikrintas skirtingų vietų rezervavimas ir vieno vairuotojo rezervacijų apribojimas.

Aplinka: Docker Linux konteineriai, Ubuntu 24.04.5 LTS, .NET 10.0.15, MySQL 8.4.13, procesui prieinami 8 loginiai procesoriai. Release build, tikra izoliuota MySQL testų bazė. Prieš matavimus įvykdytos įprastos API patikros, prisijungta ir atliktos 5 papildomos nematuojamos apšilimo rezervacijos.

| Scenarijus | Imtis | Faktinis rezultatas | Vidurkis | Mediana | P95 | Maksimumas |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| Pavienės rezervacijos | 30 užklausų | 30 × 201 | 51,14 ms | 50,79 ms | 55,52 ms | 60,84 ms |
| Du vairuotojai, ta pati vieta | 30 porų / 60 užklausų | Kiekvienoje poroje 201 + 409 | 51,00 ms | 51,17 ms | 53,14 ms | 58,93 ms |
| Du vairuotojai, skirtingos vietos | 30 porų / 60 užklausų | Kiekvienoje poroje 201 + 201 | 49,40 ms | 49,11 ms | 50,29 ms | 54,64 ms |
| Tas pats vairuotojas, dvi vietos vienoje aikštelėje | 30 porų / 60 užklausų | Kiekvienoje poroje 201 + 409 | 49,66 ms | 49,52 ms | 52,46 ms | 54,61 ms |

Iš viso 210 matuojamų užklausų: 150 sėkmingų (201), 60 tikėtų konfliktų (409), netikėtų statusų nėra. Po kiekvienos iš 90 porų SQL užklausa patikrintas konkretaus laikotarpio Created įrašų skaičius: vienas konfliktiniame scenarijuje arba du nepriklausomų rezervacijų scenarijuje. Visos patikros praėjo. Visi 4 xUnit testai praėjo, nepraleistas nė vienas.

Patikimumo kriterijus šiomis sąlygomis pasiektas. Papildoma esamo API testo patikra laiko vienos vietos užraktą ir tikrina, kad kitas vairuotojas gali rezervuoti kitą vietą nelaukdamas šios transakcijos pabaigos (10 s apsauginis testavimo terminas, ne našumo pažadas).

### Kaip interpretuoti milisekundes

- Matuojama Stopwatch trukmė nuo POST pradžios iki viso atsakymo perskaitymo. Prisijungimas ir vėlesnė SQL rezultatų patikra neįtraukti.
- Naudojamas WebApplicationFactory TestServer: API vykdomas proceso viduje, DB – tikrame MySQL konteineryje. Naršyklės, interneto ir įprasto HTTP tinklo transporto delsa nematuojama.
- Testų DB laikoma tmpfs, jungtyse Pooling=false. Įprasta programa naudoja duomenų tomą ir kitą jungčių konfigūraciją. Tai nėra tiesioginė produkcinio atsako prognozė.
- Poros paleidžiamos per bendrą signalą, tačiau nėra garantijos, kad abi DB pasiekė identišką milisekundę. Tarp porų laukiama užbaigimo. Didelės apkrovos testas neatliktas.
- P95 skaičiuojamas surikiuotos imties ceil(0,95 × N) metodu. Porinių scenarijų statistika apima abiejų užklausų, įskaitant konfliktus, atskiras trukmes; tai ne visos poros trukmė.
- Iš anksto nenustatytas našumo SLA. Laikai yra papildomas stebėjimas, o patikimumo sėkmė vertinama pagal HTTP rezultatus ir DB įrašus. Vienas sėkmingas bandymas nėra garantija visoms įmanomoms apkrovoms.

Pakartojimo komanda pateikta skyriuje „Rezervavimo matavimai“. Bandymo kodas: [ReservationMeasurements.cs](tests/ParkSpot.Tests/Support/ReservationMeasurements.cs). Pirminiai duomenys: [JSON](docs/measurements/reservations.json), [paleidimo žurnalas](docs/measurements/run.log), [išsami ataskaita](docs/measurements/reservations-report.txt). Be PARKSPOT_MEASURE=1 šie papildomi matavimai nevykdomi, testų skaičius lieka 4.

## AI panaudojimas ir rezultatų tikrinimas

Kuriant projektą naudotas OpenAI ChatGPT / Codex: sprendimų aptarimui, SQL rengimui, React sąsajai, Docker konfigūracijai, testams bei dokumentacijai.

| Pasiūlymas ar ankstesnė realizacija | Kas pakeista ir kodėl |
| --- | --- |
| EF Core ir C# migracijos | Pasirinktas Dapper, parametrizuotas RawSqlCommand ir SQL schema, kad duomenų prieiga ir užraktai būtų aiškiai matomi. |
| Minimal API | Pereita prie kontrolerių, MediatR užklausų ir handlerių dėl nuoseklios projekto struktūros. |
| Iš anksto užpildyti demonstraciniai duomenys | Atsisakyta produkcinio seederio; paskyros ir aikštelės kuriamos per registraciją bei sąsają. Testų duomenys lieka izoliuotoje bazėje. |
| HTML / JavaScript sąsaja ir vietų koordinačių laukai | Pereita prie React plano ir tiesioginio objektų pertempimo; pridėtas grupinis redagavimas. |
| SQLite paleidimas iš failo | Grįžta prie MySQL su Docker dėl rezervavimo transakcijų blokavimo masto. |

