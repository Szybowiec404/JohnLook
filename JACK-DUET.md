# Jack (~14) w DUET · instrukcja dla Szybowca i Mobbyna

JohnLook 1.6.2 Preview pozwala wybrać `Jack (~14)` jako osobną postać przez **Character → Play as**. Używa opcjonalnego peda `player_jack`, przy którym gracz może dobrać gładko ogolony wygląd przez **Outfits**. Wybór zachowuje ostatni potwierdzony preset z tego menu. Jack z epilogu RDR2 ma osobną pozycję. Co-op nadal prowadzi misje i zapis pod fabularną tożsamością Arthura lub Johna.

## Co musi mieć każdy komputer

| Zależność | Szybowiec | Mobbyn |
|---|---|---|
| JohnLook 1.6.2 Preview | Tak | Tak |
| Jack Marston – 1914, ta sama wersja na obu PC | Tak, model gracza | Tak, model jego kopii |
| JackVoice z obsługą `player_jack` | Tak, dla głosu RDR1 na własnym PC | Potrzebny tylko jeśli Mobbyn też będzie grał Jackiem |

- Zainstalować osobno **Jack Marston – 1914 v3.0.2** z jego zależnościami LML i LITE. Oba komputery muszą mieć te same pliki modelu, tekstur i strojów. Paczka DUET odsyła do autora zasobów. [Model Jacka i pliki](https://www.nexusmods.com/reddeadredemption2/mods/2000?tab=files) · [Wymagania](https://www.nexusmods.com/reddeadredemption2/mods/2000)
- Do głosu lokalnego użyć **Jack Marston Voicelines Restored – RDR1 PORT** z obsługą dodatku `player_jack` od wersji 1.5. Z pakietu głosowego potrzebne są `JackVoice.asi` i katalog `JackVoice` oraz zgodny loader wskazany przez autora. W jego INI ustawić `PlayerZero=0` i `PlayerThree=0`, żeby wyłączyć przypisanie głosu do Arthura i Johna, po czym sprawdzić, czy głos działa dla `player_jack`. Pominąć dodatki LML `Jack Text` i `Jack Bandana`, które należą do osobnej wizualnej podmiany globalnej. JohnLook wykrywa obecność plików, a odtwarzaniem zarządza JackVoice. [Pakiet głosowy i ustawienia](https://www.nexusmods.com/reddeadredemption2/mods/11786?tab=description)

## Próba na dwóch komputerach

1. Na kopii profilu wybrać **Play as Jack (~14)** i w **Outfits** znaleźć gładko ogolony wariant ze screena. Zweryfikowany numer zapisze się w `[Jack] Preset` w `JohnLook.ini`. Pierwszy wybór używa domyślnego natywnego presetu. Numer zestawu ze screena wymaga ustalenia w grze.
2. Szybowiec porównuje Jacka z Johnem pieszo i w siodle. JohnLook stosuje `0.96` do skali modelu dodatku. To punkt wyjścia dla niższej sylwetki, więc porównanie wzrostu wymaga obu modeli na równej ziemi. Głos sprawdzić na zwykłym powitaniu NPC i po zmianie postaci z powrotem.
3. Mobbyn sprawdza model, twarz, strój i wzrost Jacka po pierwszym dołączeniu oraz po ponownym wejściu w zasięg. Komunikat `Jack (~14): Co-op stand-in scale 0.96` oznacza, że JohnLook na jego komputerze dopasował skalę peda utworzonego przez Co-op. Dźwięk JackVoice działa lokalnie i nie jest przekazywany przez DUET.
