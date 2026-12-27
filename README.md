# PDFCraft Touch Navigator 1.1.0

Niezależny dodatek dla **PDFCraft 0.23.2** na Windows 10/11 (x64). Nie zmienia oryginalnego programu, nie przejmuje domyślnego skojarzenia PDF i nie wysyła dokumentów do Internetu. Wymaga zainstalowanego PDFCraft wraz z `pdfcraft-cli.exe`.

## Instalacja i użycie

1. Uruchom `PDFCraft-TouchNavigator-1.1.0.msi` i zainstaluj dodatek standardowym Instalatorem Windows. Administrator nie jest wymagany. Pakiet jest niezależny i niepodpisany cyfrowo. Jeżeli system lub dostawca pliku zgłosi wykrycie szkodliwego oprogramowania, nie uruchamiaj go.
2. Uruchom z Menu Start **PDFCraft Touch Navigator**. Dodatek otworzy zarządzane okno PDFCraft (oryginalny program).
3. Otwórz PDF w tym oknie. W Eksploratorze plików możesz też wybrać opcję **Otwórz w PDFCraft Touch Navigator** w menu kontekstowym PDF (Windows 11: w razie potrzeby „Pokaż więcej opcji”).
4. Strzałka **←** przechodzi do poprzedniego pliku, **→** do następnego. Pliki PDF z tego samego katalogu są sortowane naturalnie według nazw: `1.pdf`, `2.pdf`, `10.pdf`. Nawigacja nie zapętla się, nie przeszukuje podfolderów i nie zmienia kolejności stron.
5. W systemowym trybie tabletu na dotykowym ekranie pojawiają się dwa duże koła ze strzałkami po bokach widoku PDF. W ustawieniach dodatku w zasobniku systemowym możesz wymusić ich ciągłe wyświetlanie lub ukryć je; zerknij pod strzałkę ukrytych ikon obok zegara. Windows 11 nie ma oddzielnego przełącznika trybu tabletu, więc auto zależy od sygnału sprzętowego czujnika.
6. W menu ikony obok zegara można wyłączyć klawiaturę, ręcznie przejść do pliku lub zamknąć sam dodatek. Dokumenty pozostają w otwartych kartach; przejście do istniejącej karty nie otwiera drugiej kopii. Niezapisane zmiany nie są odrzucane.

## Ograniczenia

- Uruchamiaj okno **przez dodatek**, nie zwykły skrót PDFCraft. Sterowanie jest domyślnie wyłączone w oficjalnej aplikacji, więc dodatek nie ingeruje w już działające zwykłe okna.
- Przyciski i klawiatura działają w aktywnym zarządzanym oknie podczas czytania, z wyłączeniem formularzy, edycji, okien dialogowych i rozpoznanej aktywności w polach tekstowych. Ustawienie klawiatury można ręcznie wyłączyć.
- Wersja 1.1 rejestruje wyłącznie dwa zwykłe skróty Windows podczas aktywnego czytania i wyrejestrowuje je, gdy okno PDFCraft traci fokus. Nie używa globalnego hooka klawiatury ani nie odczytuje stanów innych klawiszy. Jeśli skróty są zajęte, nadal działają przyciski dotykowe.
- Wykrywanie trybu tabletu zależy od systemu i sprzętu. Na zwykłym laptopie dotykowym wybierz „Zawsze pokazuj”, jeśli system nie sygnalizuje sytuacji jako trybu tabletu.
- Dodatek korzysta z lokalnego oficjalnego kanału `--control` na losowym porcie loopback i odrębnego losowego tokena na sesję. Token trafia tylko do środowiska uruchomionego PDFCraft i CLI. Żaden port sieciowy na zewnętrznym interfejsie nie jest otwierany.
- Przy dużych folderach i wielu otwartych kartach działanie zależy od wydajności PDFCraft. Dodatek celowo nie zamyka żadnego PDF automatycznie.
- Wersje PDFCraft inne niż 0.23.2 nie były testowane.

## Odinstalowanie

Wyłącz dodatek w zasobniku, a następnie w Ustawieniach Windows → Aplikacje → Zainstalowane aplikacje wybierz PDFCraft Touch Navigator → Odinstaluj. PDFCraft i dokumenty zostaną nietknięte. Jeśli wcześniej zainstalowałeś wersję 1.0 z EXE, usuń ją przed uruchomieniem MSI.

## Kompilacja

Na Windows z .NET Framework 4.8 (standardowo Windows 10/11), uruchom `build.ps1`. Kompilacja nie wymaga pobierania zależności. Instalator to standardowa baza Windows Installer, bez własnego kodu wykonywalnego instalatora lub niestandardowych akcji. Kod źródłowy w `src` jest MIT; PDFCraft nie jest częścią tej paczki. Nazwa PDFCraft służy wyłącznie wskazaniu kompatybilnego programu. Projekt nie jest oficjalnym produktem ArtCraft.

Plik `PdfCraftTouchNavigator.exe` może również działać bez instalacji. Opcjonalny argument `--always-buttons` wymusza przyciski w danej sesji (na przykład przy testowaniu na komputerze bez dotyku). Test integracyjny jest w `tests/Integration.cs`; sprawdza sortowanie, przejścia, polskie znaki, karty i integralność plików na zainstalowanym PDFCraft.


## Status of binary distribution
The source is available for inspection. Google Drive flagged the unsigned installer, despite a local Microsoft Defender scan reporting no threats. The binary release is withheld pending independent review; do not bypass security warnings. Tests verify file navigation and source integrity, but the complete MSI installation and physical touchscreen have not been tested on the target device.
