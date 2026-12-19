# JohnLook – projekt nowych postaci

Zakres przyszłej zmiany obejmuje pięć postaci fabularnych, warianty Charlesa i Sadie z ciałami RDO oraz własną postać RDO. Wszystkie wybory trafiają do zakładki **Character** JohnLook. **Outfits** pokazuje stroje pasujące do aktualnego modelu, a **Hair** udostępnia edycję, jeśli model ma odpowiednie zasoby.

## Postacie fabularne

| Postać | Pierwszy wariant do sprawdzenia | Priorytet próby w grze |
|---|---|---|
| Hosea | Model z obozu gangu i jego pełny strój | Twarz, sylwetka, chód i dosiad |
| Javier | Model z obozu gangu i strój z ponczem, jeśli występuje jako kompletny preset | Poncho w siodle i bez przenikania przez pas |
| Dutch | Model gangu i strój z kamizelką | Własna animacja chodu i pełny strój po przerywniku |
| Abigail | Model z epilogu z kompletnym strojem | Kobieca sylwetka, animacje i ubrania po obozie oraz szafie |
| Jack | Model Jacka z epilogu, z osobną próbą wariantu odpowiadającego pomysłowi czternastolatka, jeśli gra zawiera zgodny model | Odpowiednia sylwetka, widoczne dłonie, dosiad i zasięg animacji |

Na kopii zapisu dla każdego kandydata sprawdzić nazwę modelu i liczbę dostępnych presetów. Zachować tylko kompletne stroje, z własnymi elementami twarzy, włosów, zarostu i ciała. Zarejestrować zweryfikowany model, etykietę, domyślny preset oraz zgodne animacje i głos. Przez istniejące `Appear as` zmieniać wygląd. Autorstwo misji i tożsamość bieżącego zapisu pozostają właściwościami historii gry. Brakująca animacja lub niekompletny model blokują dany wariant przed włączeniem do menu.

## Charles i Sadie z garderobą RDO

| Wariant | Ciało i ubrania | Twarz i karnacja |
|---|---|---|
| Charles (RDO) | `mp_male`, męskie kategorie z `OnlineWardrobe` | Sprawdzić głowę Charlesa i dopasować karnację twarzy, szyi, dłoni i ciała. Jeśli gra odrzuca tagi głowy, osobno przetestować wygląd z kreatora RDO zbliżony do Charlesa. |
| Sadie (RDO) | `mp_female`, damskie kategorie z `OnlineWardrobe` | Sprawdzić głowę Sadie, włosy i spójność karnacji. Rękawy, rękawice i buty muszą pasować do kobiecego ciała. |

Użyć obecnych `CaptureCats`, `CompanionMerge` i `OnlineWardrobe` do próby w trybie fabularnym. Każdy profil RDO zapisuje model i dozwolony zestaw kategorii. Menu filtruje katalog po bazie modelu, a odczyt własnego profilu odrzuca niezgodne elementy. Stroje fabularne Charlesa i Sadie pozostają dostępne jako odrębne wybory. Najpierw potwierdzić garderobę z menu i przy namiocie. Damskie ubrania Online w General Goods są osobną próbą po sprawdzeniu zgodności katalogu i zasobów.

## Własna postać RDO

W **Character** dodać wybór **My RDO character** z bazą `mp_male` lub `mp_female` i lokalnymi slotami. Pierwszy wariant korzysta z istniejącego edytora `OnlineWardrobe` w fabule. Profil zawiera nazwę, bazę modelu, części twarzy i ciała, odcienie oraz wybrany strój. Kolejne uruchomienie przywraca ostatni aktywny slot. Ewentualny import jest osobnym etapem, jeśli dostępne jest lokalne, zgodne źródło wyglądu postaci użytkownika.

## Kolejność i kryteria odbioru

1. Sprawdzić pięć modeli fabularnych i dodać po jednym pełnym stroju bazowym. Dla każdej postaci przejść zmianę presetu, wejście do szafy i wyjście, rozłożenie i zwinięcie obozu, wsiadanie oraz zmianę stroju z konia.
2. Sprawdzić Charlesa i Sadie na dwóch bazach RDO. Po zmianie kurtki, butów lub rękawic postać zachowuje twarz, sylwetkę i karnację. Rozpocząć od kilku ubrań z każdej kategorii i sprawdzić, czy menu odrzuca części z drugiej bazy.
3. Dodać własne profile RDO po obu stronach katalogu. Po restarcie i ponownym dołączeniu postać zachowuje model, twarz, ciało i strój. W sesji na dwóch komputerach partner widzi ten sam wygląd.

Punktem wyjścia jest lokalny [research Charlesa i Sadie](../../00-PM/RESEARCH-POSTACIE-RDO.md) oraz [raport z garderoby przy namiocie](../../00-PM/RAPORT-t27-WARDROBE.md).
