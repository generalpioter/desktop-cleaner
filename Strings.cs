// Desktop Cleaner / Sprzątacz Pulpitu — texts in 6 languages.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DesktopCleaner
{
    // ───────────────────────────── Languages ─────────────────────────────
    public static class L
    {
        public static readonly string[] Codes = { "en", "pl", "de", "fr", "es", "uk" };
        public static readonly string[] Names = { "English", "Polski", "Deutsch", "Français", "Español", "Українська" };
        public static int Lang = 0;

        public static void Set(string code)
        {
            if (string.IsNullOrEmpty(code) || code == "auto") code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            int i = Array.IndexOf(Codes, code);
            Lang = i < 0 ? 0 : i;
        }

        //                                          en, pl, de, fr, es, uk
        static readonly Dictionary<string, string[]> S = new Dictionary<string, string[]>
        {
            { "title", new[] { "Desktop Cleaner", "Sprzątacz Pulpitu", "Desktop-Aufräumer", "Nettoyeur de bureau", "Limpiador de escritorio", "Прибиральник робочого столу" } },
            { "folder", new[] { "Cleaning:", "Sprzątany folder:", "Aufzuräumen:", "Dossier à ranger :", "Carpeta a limpiar:", "Прибираємо:" } },
            { "change", new[] { "Change…", "Zmień…", "Ändern…", "Changer…", "Cambiar…", "Змінити…" } },
            { "refresh", new[] { "Refresh", "Odśwież", "Aktualisieren", "Actualiser", "Actualizar", "Оновити" } },
            { "language", new[] { "Language:", "Język:", "Sprache:", "Langue :", "Idioma:", "Мова:" } },
            { "langAuto", new[] { "Automatic", "Automatyczny", "Automatisch", "Automatique", "Automático", "Автоматично" } },
            { "folderName", new[] { "Main folder name:", "Nazwa głównego folderu:", "Name des Hauptordners:", "Nom du dossier principal :", "Nombre de la carpeta principal:", "Назва головної папки:" } },
            { "dateFolders", new[] { "Split by month ({0})", "Dziel na miesiące ({0})", "Nach Monat aufteilen ({0})", "Classer par mois ({0})", "Separar por mes ({0})", "Розкладати за місяцями ({0})" } },
            { "categories", new[] { "Categories…", "Kategorie…", "Kategorien…", "Catégories…", "Categorías…", "Категорії…" } },
            { "keepShortcuts", new[] { "Leave shortcuts on the desktop", "Zostaw skróty na pulpicie", "Verknüpfungen auf dem Desktop lassen", "Laisser les raccourcis sur le bureau", "Dejar los accesos directos en el escritorio", "Залишати ярлики на робочому столі" } },
            { "olderThan", new[] { "Only items not changed for (days, 0 = all):", "Tylko nieruszane od (dni, 0 = wszystkie):", "Nur seit (Tagen, 0 = alle) unveränderte Elemente:", "Seulement les éléments non modifiés depuis (jours, 0 = tous) :", "Solo elementos sin cambios desde hace (días, 0 = todos):", "Лише не змінені протягом (днів, 0 = усі):" } },
            { "colName", new[] { "Name", "Nazwa", "Name", "Nom", "Nombre", "Назва" } },
            { "colCat", new[] { "Goes to", "Trafi do", "Kommt nach", "Va dans", "Va a", "Потрапить до" } },
            { "colMod", new[] { "Modified", "Zmodyfikowano", "Geändert", "Modifié", "Modificado", "Змінено" } },
            { "colSize", new[] { "Size", "Rozmiar", "Größe", "Taille", "Tamaño", "Розмір" } },
            { "colFolder", new[] { "Location", "Lokalizacja", "Ort", "Emplacement", "Ubicación", "Розташування" } },
            { "selAll", new[] { "Select all", "Zaznacz wszystko", "Alle auswählen", "Tout cocher", "Marcar todo", "Позначити все" } },
            { "selNone", new[] { "Select none", "Odznacz wszystko", "Keine auswählen", "Tout décocher", "Desmarcar todo", "Зняти позначки" } },
            { "tidy", new[] { "Tidy up selected", "Uporządkuj zaznaczone", "Ausgewählte aufräumen", "Ranger la sélection", "Ordenar lo marcado", "Упорядкувати позначене" } },
            { "recycle", new[] { "Move to Recycle Bin", "Przenieś do Kosza", "In den Papierkorb", "Mettre à la corbeille", "Mover a la papelera", "У кошик" } },
            { "history", new[] { "History / Undo…", "Historia / Cofnij…", "Verlauf / Rückgängig…", "Historique / Annuler…", "Historial / Deshacer…", "Історія / Скасувати…" } },
            { "duplicates", new[] { "Find duplicates…", "Znajdź duplikaty…", "Duplikate finden…", "Trouver les doublons…", "Buscar duplicados…", "Знайти дублікати…" } },
            { "open", new[] { "Open main folder", "Otwórz główny folder", "Hauptordner öffnen", "Ouvrir le dossier principal", "Abrir carpeta principal", "Відкрити головну папку" } },
            { "tidyFolder", new[] { "Tidied Desktop", "Uporządkowany pulpit", "Aufgeräumter Desktop", "Bureau rangé", "Escritorio ordenado", "Упорядкований робочий стіл" } },
            { "badName", new[] {
                "\"{0}\" can't be used as a folder name.\nDon't use these characters:  \\ / : * ? \" < > |",
                "\"{0}\" nie może być nazwą folderu.\nNie używaj znaków:  \\ / : * ? \" < > |",
                "\"{0}\" kann nicht als Ordnername verwendet werden.\nDiese Zeichen sind nicht erlaubt:  \\ / : * ? \" < > |",
                "« {0} » ne peut pas servir de nom de dossier.\nN'utilisez pas ces caractères :  \\ / : * ? \" < > |",
                "\"{0}\" no se puede usar como nombre de carpeta.\nNo uses estos caracteres:  \\ / : * ? \" < > |",
                "«{0}» не можна використати як назву папки.\nНе використовуйте символи:  \\ / : * ? \" < > |" } },
            { "status", new[] {
                "Items: {0}, selected: {1} ({2}). Double-click an item to open it. Click a column title to sort.",
                "Elementy: {0}, zaznaczone: {1} ({2}). Kliknij dwukrotnie, aby otworzyć. Kliknij nagłówek kolumny, aby posortować.",
                "Elemente: {0}, ausgewählt: {1} ({2}). Doppelklick öffnet ein Element. Klick auf eine Spaltenüberschrift sortiert.",
                "Éléments : {0}, cochés : {1} ({2}). Double-cliquez pour ouvrir. Cliquez sur un titre de colonne pour trier.",
                "Elementos: {0}, marcados: {1} ({2}). Doble clic para abrir. Clic en un título de columna para ordenar.",
                "Елементів: {0}, позначено: {1} ({2}). Двічі клацніть, щоб відкрити. Клацніть заголовок стовпця, щоб сортувати." } },
            { "done", new[] {
                "Moved into \"{1}\": {0}. You can undo this in History.",
                "Przeniesiono do \"{1}\": {0}. Można to cofnąć w Historii.",
                "In den Ordner „{1}“ verschoben: {0}. Kann im Verlauf rückgängig gemacht werden.",
                "Déplacés dans « {1} » : {0}. Annulable depuis l'historique.",
                "Movidos a \"{1}\": {0}. Puedes deshacerlo en el Historial.",
                "Переміщено до «{1}»: {0}. Це можна скасувати в Історії." } },
            { "failed", new[] {
                "Could not be handled ({0}) — maybe open in another program:",
                "Nie udało się ({0}) — może są otwarte w innym programie:",
                "Fehlgeschlagen ({0}) – vielleicht in einem anderen Programm geöffnet:",
                "Échec ({0}) — peut-être ouverts dans un autre programme :",
                "No se pudo ({0}); quizá están abiertos en otro programa:",
                "Не вдалося ({0}) — можливо, відкриті в іншій програмі:" } },
            { "confirmRecycle", new[] {
                "Move to the Recycle Bin: {0} ({1})?\n\nYou can restore them from the Recycle Bin later.",
                "Przenieść do Kosza elementy: {0} ({1})?\n\nMożna je później przywrócić z Kosza.",
                "In den Papierkorb verschieben: {0} ({1})?\n\nSie lassen sich später aus dem Papierkorb wiederherstellen.",
                "Mettre à la corbeille : {0} ({1}) ?\n\nVous pourrez les restaurer depuis la corbeille.",
                "¿Mover a la papelera: {0} ({1})?\n\nPodrás restaurarlos desde la papelera.",
                "Перемістити в кошик елементів: {0} ({1})?\n\nЇх можна буде відновити з кошика." } },
            { "recycled", new[] { "Moved to the Recycle Bin: {0}.", "Przeniesiono do Kosza: {0}.", "In den Papierkorb verschoben: {0}.", "Mis à la corbeille : {0}.", "Movidos a la papelera: {0}.", "Переміщено в кошик: {0}." } },
            { "undone", new[] { "Put back where they were: {0}.", "Przywrócono na miejsce: {0}.", "An den alten Ort zurückgelegt: {0}.", "Remis à leur place : {0}.", "Devueltos a su sitio: {0}.", "Повернуто на місце: {0}." } },
            { "notFound", new[] { "not found", "nie znaleziono", "nicht gefunden", "introuvable", "no encontrado", "не знайдено" } },
            { "nothingSel", new[] { "Select at least one item first.", "Najpierw zaznacz przynajmniej jeden element.", "Bitte zuerst mindestens ein Element auswählen.", "Cochez d'abord au moins un élément.", "Marca primero al menos un elemento.", "Спочатку позначте хоча б один елемент." } },
            { "empty", new[] { "Nothing to tidy here — the desktop is clean!", "Nie ma tu czego sprzątać — pulpit jest czysty!", "Hier gibt es nichts aufzuräumen – der Desktop ist sauber!", "Rien à ranger ici — le bureau est propre !", "No hay nada que ordenar: ¡el escritorio está limpio!", "Тут нічого прибирати — робочий стіл чистий!" } },
            { "pick", new[] { "Choose the folder to tidy", "Wybierz folder do posprzątania", "Ordner zum Aufräumen wählen", "Choisissez le dossier à ranger", "Elige la carpeta que quieres ordenar", "Виберіть папку для прибирання" } },
            { "folderItem", new[] { "folder", "folder", "Ordner", "dossier", "carpeta", "папка" } },
            { "oldInstallers", new[] {
                "Old installers (not changed for 30+ days): {0}, taking {1}. Click here to select only them.",
                "Stare instalatory (nieruszane od 30+ dni): {0}, zajmują {1}. Kliknij tutaj, aby zaznaczyć tylko je.",
                "Alte Installationsdateien (seit 30+ Tagen unverändert): {0}, belegen {1}. Hier klicken, um nur diese auszuwählen.",
                "Anciens installateurs (non modifiés depuis 30 jours ou plus) : {0}, soit {1}. Cliquez ici pour ne cocher qu'eux.",
                "Instaladores antiguos (sin cambios en 30+ días): {0}, ocupan {1}. Haz clic aquí para marcar solo esos.",
                "Старі інсталятори (не змінювалися 30+ днів): {0}, займають {1}. Клацніть тут, щоб позначити лише їх." } },
            { "trayOpen", new[] { "Open", "Otwórz", "Öffnen", "Ouvrir", "Abrir", "Відкрити" } },
            { "trayTidy", new[] { "Tidy up now", "Posprzątaj teraz", "Jetzt aufräumen", "Ranger maintenant", "Ordenar ahora", "Прибрати зараз" } },
            { "trayExit", new[] { "Exit", "Zakończ", "Beenden", "Quitter", "Salir", "Вийти" } },
            { "trayStill", new[] {
                "Still running here. Right-click the icon for options.",
                "Nadal działam tutaj. Kliknij ikonę prawym przyciskiem, aby zobaczyć opcje.",
                "Läuft hier weiter. Rechtsklick auf das Symbol für Optionen.",
                "Toujours actif ici. Clic droit sur l'icône pour les options.",
                "Sigo funcionando aquí. Haz clic derecho en el icono para ver opciones.",
                "Програма працює тут. Клацніть значок правою кнопкою для параметрів." } },
            { "histTitle", new[] { "History", "Historia", "Verlauf", "Historique", "Historial", "Історія" } },
            { "histInfo", new[] {
                "Each tidy-up can be undone. Items go back to where they were.",
                "Każde porządki można cofnąć. Elementy wrócą tam, gdzie były.",
                "Jedes Aufräumen lässt sich rückgängig machen. Die Elemente kommen an ihren alten Ort zurück.",
                "Chaque rangement peut être annulé. Les éléments retournent à leur place.",
                "Cada orden se puede deshacer. Los elementos vuelven a su sitio.",
                "Кожне прибирання можна скасувати. Елементи повернуться на свої місця." } },
            { "histWhen", new[] { "When", "Kiedy", "Wann", "Quand", "Cuándo", "Коли" } },
            { "histCount", new[] { "Items", "Elementy", "Elemente", "Éléments", "Elementos", "Елементи" } },
            { "histWhere", new[] { "Folder", "Folder", "Ordner", "Dossier", "Carpeta", "Папка" } },
            { "histUndo", new[] { "Undo selected", "Cofnij zaznaczone", "Ausgewähltes rückgängig", "Annuler la sélection", "Deshacer lo seleccionado", "Скасувати вибране" } },
            { "histEmpty", new[] { "No tidy-ups to undo yet.", "Nie ma jeszcze porządków do cofnięcia.", "Noch nichts zum Rückgängigmachen.", "Aucun rangement à annuler pour l'instant.", "Todavía no hay nada que deshacer.", "Поки що нічого скасовувати." } },
            { "close", new[] { "Close", "Zamknij", "Schließen", "Fermer", "Cerrar", "Закрити" } },
            { "dupTitle", new[] { "Duplicates", "Duplikaty", "Duplikate", "Doublons", "Duplicados", "Дублікати" } },
            { "dupInfo", new[] {
                "Identical files on the desktop and in the main folder. In each group the oldest copy stays unticked, so it is kept.",
                "Identyczne pliki na pulpicie i w głównym folderze. W każdej grupie najstarsza kopia jest odznaczona, więc zostanie.",
                "Identische Dateien auf dem Desktop und im Hauptordner. In jeder Gruppe bleibt die älteste Kopie unmarkiert und wird behalten.",
                "Fichiers identiques sur le bureau et dans le dossier principal. Dans chaque groupe, la copie la plus ancienne reste décochée et est conservée.",
                "Archivos idénticos en el escritorio y en la carpeta principal. En cada grupo la copia más antigua queda sin marcar y se conserva.",
                "Однакові файли на робочому столі та в головній папці. У кожній групі найстаріша копія не позначена, тож її буде збережено." } },
            { "dupSearching", new[] { "Searching… files checked: {0}", "Szukam… sprawdzone pliki: {0}", "Suche läuft… geprüfte Dateien: {0}", "Recherche… fichiers vérifiés : {0}", "Buscando… archivos revisados: {0}", "Пошук… перевірено файлів: {0}" } },
            { "dupNone", new[] { "No duplicates found.", "Nie znaleziono duplikatów.", "Keine Duplikate gefunden.", "Aucun doublon trouvé.", "No se encontraron duplicados.", "Дублікатів не знайдено." } },
            { "dupFound", new[] {
                "Groups of identical files: {0}. Ticked copies take up {1}.",
                "Grupy identycznych plików: {0}. Zaznaczone kopie zajmują {1}.",
                "Gruppen identischer Dateien: {0}. Markierte Kopien belegen {1}.",
                "Groupes de fichiers identiques : {0}. Les copies cochées occupent {1}.",
                "Grupos de archivos idénticos: {0}. Las copias marcadas ocupan {1}.",
                "Груп однакових файлів: {0}. Позначені копії займають {1}." } },
            { "dupGroup", new[] { "Group {0} — {1} each", "Grupa {0} — po {1}", "Gruppe {0} – je {1}", "Groupe {0} — {1} chacun", "Grupo {0}: {1} cada uno", "Група {0} — по {1}" } },
            { "catTitle", new[] { "Categories", "Kategorie", "Kategorien", "Catégories", "Categorías", "Категорії" } },
            { "catName", new[] { "Folder name", "Nazwa folderu", "Ordnername", "Nom du dossier", "Nombre de carpeta", "Назва папки" } },
            { "catExts", new[] { "File types (extensions)", "Typy plików (rozszerzenia)", "Dateitypen (Endungen)", "Types de fichiers (extensions)", "Tipos de archivo (extensiones)", "Типи файлів (розширення)" } },
            { "catHint", new[] {
                "Type extensions separated by spaces, e.g. .jpg .png. Add a category in the empty last row. To delete one, click the grey box at the start of its row and press Delete. Folders go to \"{0}\", everything else to \"{1}\".",
                "Wpisz rozszerzenia oddzielone spacjami, np. .jpg .png. Nową kategorię dodaj w pustym ostatnim wierszu. Aby usunąć, kliknij szare pole na początku wiersza i naciśnij Delete. Foldery trafiają do \"{0}\", wszystko inne do \"{1}\".",
                "Endungen durch Leerzeichen trennen, z. B. .jpg .png. Neue Kategorie in der leeren letzten Zeile anlegen. Zum Löschen das graue Feld am Zeilenanfang anklicken und Entf drücken. Ordner kommen nach „{0}“, alles andere nach „{1}“.",
                "Saisissez les extensions séparées par des espaces, ex. .jpg .png. Ajoutez une catégorie dans la dernière ligne vide. Pour en supprimer une, cliquez sur la case grise au début de sa ligne et appuyez sur Suppr. Les dossiers vont dans « {0} », tout le reste dans « {1} ».",
                "Escribe las extensiones separadas por espacios, p. ej. .jpg .png. Añade una categoría en la última fila vacía. Para borrar una, haz clic en el cuadro gris al inicio de su fila y pulsa Supr. Las carpetas van a \"{0}\" y todo lo demás a \"{1}\".",
                "Вводьте розширення через пробіл, напр. .jpg .png. Нову категорію додайте в порожньому останньому рядку. Щоб видалити, клацніть сіре поле на початку рядка й натисніть Delete. Папки потрапляють до «{0}», усе інше — до «{1}»." } },
            { "catReset", new[] { "Restore defaults", "Przywróć domyślne", "Standard wiederherstellen", "Rétablir par défaut", "Restaurar predeterminados", "Відновити типові" } },
            { "ok", new[] { "OK", "OK", "OK", "OK", "Aceptar", "OK" } },
            { "cancel", new[] { "Cancel", "Anuluj", "Abbrechen", "Annuler", "Cancelar", "Скасувати" } },
            { "Images", new[] { "Images", "Obrazy", "Bilder", "Images", "Imágenes", "Зображення" } },
            { "Documents", new[] { "Documents", "Dokumenty", "Dokumente", "Documents", "Documentos", "Документи" } },
            { "Videos", new[] { "Videos", "Filmy", "Videos", "Vidéos", "Vídeos", "Відео" } },
            { "Music", new[] { "Music", "Muzyka", "Musik", "Musique", "Música", "Музика" } },
            { "Archives", new[] { "Archives", "Archiwa", "Archive", "Archives", "Archivos comprimidos", "Архіви" } },
            { "Installers", new[] { "Installers", "Instalatory", "Installationsdateien", "Installateurs", "Instaladores", "Інсталятори" } },
            { "Code", new[] { "Code", "Kod", "Code", "Code", "Código", "Код" } },
            { "Shortcuts", new[] { "Shortcuts", "Skróty", "Verknüpfungen", "Raccourcis", "Accesos directos", "Ярлики" } },
            { "Folders", new[] { "Folders", "Foldery", "Ordner", "Dossiers", "Carpetas", "Папки" } },
            { "Other", new[] { "Other", "Inne", "Sonstiges", "Autres", "Otros", "Інше" } },
            // ── added: more menu, theme, watching, automatic cleaning, export/import, reports ──
            { "more", new[] { "More ▾", "Więcej ▾", "Mehr ▾", "Plus ▾", "Más ▾", "Більше ▾" } },
            { "theme", new[] { "Theme:", "Motyw:", "Design:", "Thème :", "Tema:", "Тема:" } },
            { "themeAuto", new[] { "Like Windows", "Jak w Windows", "Wie Windows", "Comme Windows", "Como Windows", "Як у Windows" } },
            { "themeLight", new[] { "Light", "Jasny", "Hell", "Clair", "Claro", "Світла" } },
            { "themeDark", new[] { "Dark", "Ciemny", "Dunkel", "Sombre", "Oscuro", "Темна" } },
            { "watch", new[] { "Watch for new files", "Pilnuj nowych plików", "Auf neue Dateien achten", "Surveiller les nouveaux fichiers", "Vigilar archivos nuevos", "Стежити за новими файлами" } },
            { "toastTitle", new[] { "New on the desktop", "Nowe na pulpicie", "Neu auf dem Desktop", "Nouveau sur le bureau", "Nuevo en el escritorio", "Нове на робочому столі" } },
            { "toastMore", new[] { "…and {0} more", "…i jeszcze {0}", "…und {0} weitere", "…et {0} de plus", "…y {0} más", "…і ще {0}" } },
            { "toastMove", new[] { "Tidy up", "Uporządkuj", "Aufräumen", "Ranger", "Ordenar", "Упорядкувати" } },
            { "toastKeep", new[] { "Leave it", "Zostaw", "Lassen", "Laisser", "Dejar", "Залишити" } },
            { "toastMoved", new[] { "Done ✓", "Gotowe ✓", "Erledigt ✓", "Fait ✓", "Hecho ✓", "Готово ✓" } },
            { "autoMenu", new[] { "Automatic cleaning…", "Automatyczne sprzątanie…", "Automatisches Aufräumen…", "Rangement automatique…", "Limpieza automática…", "Автоматичне прибирання…" } },
            { "autoTitle", new[] { "Automatic cleaning", "Automatyczne sprzątanie", "Automatisches Aufräumen", "Rangement automatique", "Limpieza automática", "Автоматичне прибирання" } },
            { "autoStartup", new[] { "Start with Windows (icon next to the clock)", "Uruchamiaj z Windows (ikona przy zegarze)", "Mit Windows starten (Symbol neben der Uhr)", "Démarrer avec Windows (icône près de l'horloge)", "Iniciar con Windows (icono junto al reloj)", "Запускати з Windows (значок біля годинника)" } },
            { "autoOff", new[] { "Don't tidy automatically", "Nie sprzątaj automatycznie", "Nicht automatisch aufräumen", "Ne pas ranger automatiquement", "No ordenar automáticamente", "Не прибирати автоматично" } },
            { "autoDaily", new[] { "Every day", "Codziennie", "Täglich", "Tous les jours", "Todos los días", "Щодня" } },
            { "autoWeekly", new[] { "Every week on", "Co tydzień w dniu", "Jede Woche am", "Chaque semaine le", "Cada semana el", "Щотижня в день" } },
            { "autoAt", new[] { "Time:", "Godzina:", "Uhrzeit:", "Heure :", "Hora:", "Час:" } },
            { "autoDays", new[] { "Only items not changed for (days):", "Tylko nieruszane od (dni):", "Nur seit (Tagen) unveränderte Elemente:", "Seulement les éléments non modifiés depuis (jours) :", "Solo elementos sin cambios desde hace (días):", "Лише не змінені протягом (днів):" } },
            { "autoNote", new[] {
                "Automatic cleaning uses your other settings (shortcuts, month folders, main folder name). Every run appears in History and can be undone. If the computer is off at that time, it runs at the next start.",
                "Automatyczne sprzątanie używa pozostałych ustawień (skróty, foldery miesięczne, nazwa głównego folderu). Każde uruchomienie trafia do Historii i można je cofnąć. Jeśli komputer będzie wtedy wyłączony, sprzątanie odbędzie się przy następnym uruchomieniu.",
                "Das automatische Aufräumen verwendet Ihre übrigen Einstellungen (Verknüpfungen, Monatsordner, Name des Hauptordners). Jeder Durchlauf erscheint im Verlauf und kann rückgängig gemacht werden. Ist der Computer zu dieser Zeit aus, wird beim nächsten Start aufgeräumt.",
                "Le rangement automatique utilise vos autres réglages (raccourcis, dossiers par mois, nom du dossier principal). Chaque passage apparaît dans l'historique et peut être annulé. Si l'ordinateur est éteint à ce moment-là, il a lieu au prochain démarrage.",
                "La limpieza automática usa tus demás ajustes (accesos directos, carpetas por mes, nombre de la carpeta principal). Cada ejecución aparece en el Historial y se puede deshacer. Si el ordenador está apagado a esa hora, se hará en el siguiente inicio.",
                "Автоматичне прибирання використовує інші ваші налаштування (ярлики, папки за місяцями, назва головної папки). Кожен запуск з'являється в Історії, і його можна скасувати. Якщо комп'ютер у цей час вимкнений, прибирання відбудеться під час наступного запуску." } },
            { "autoNext", new[] { "Next automatic cleaning: {0}", "Następne automatyczne sprzątanie: {0}", "Nächstes automatisches Aufräumen: {0}", "Prochain rangement automatique : {0}", "Próxima limpieza automática: {0}", "Наступне автоматичне прибирання: {0}" } },
            { "closeToTray", new[] {
                "Still running next to the clock, because automatic cleaning or watching is on. Choose Exit in the icon's menu to close completely.",
                "Nadal działam przy zegarze, bo włączone jest automatyczne sprzątanie lub pilnowanie. Aby całkiem zamknąć, wybierz Zakończ w menu ikony.",
                "Läuft weiter neben der Uhr, weil automatisches Aufräumen oder Überwachung aktiv ist. Zum vollständigen Schließen „Beenden“ im Symbolmenü wählen.",
                "Toujours actif près de l'horloge, car le rangement automatique ou la surveillance est activé. Pour quitter complètement, choisissez Quitter dans le menu de l'icône.",
                "Sigo funcionando junto al reloj porque la limpieza automática o la vigilancia está activada. Para cerrar del todo, elige Salir en el menú del icono.",
                "Програма працює біля годинника, бо ввімкнено автоприбирання або стеження. Щоб повністю закрити, виберіть «Вийти» в меню значка." } },
            { "exportMenu", new[] { "Export settings…", "Eksportuj ustawienia…", "Einstellungen exportieren…", "Exporter les réglages…", "Exportar ajustes…", "Експортувати налаштування…" } },
            { "importMenu", new[] { "Import settings…", "Importuj ustawienia…", "Einstellungen importieren…", "Importer des réglages…", "Importar ajustes…", "Імпортувати налаштування…" } },
            { "settingsFile", new[] { "Desktop Cleaner settings", "Ustawienia Sprzątacza Pulpitu", "Desktop-Aufräumer-Einstellungen", "Réglages du Nettoyeur de bureau", "Ajustes del Limpiador de escritorio", "Налаштування Прибиральника" } },
            { "exported", new[] {
                "Settings saved to:\n{0}\n\nSend this file to someone; they can load it with Import settings.",
                "Zapisano ustawienia w pliku:\n{0}\n\nWyślij ten plik komuś — wczyta go przez Importuj ustawienia.",
                "Einstellungen gespeichert unter:\n{0}\n\nSchicken Sie die Datei weiter; sie lässt sich mit „Einstellungen importieren“ laden.",
                "Réglages enregistrés dans :\n{0}\n\nEnvoyez ce fichier à quelqu'un : il pourra le charger avec Importer des réglages.",
                "Ajustes guardados en:\n{0}\n\nEnvía este archivo a otra persona; podrá cargarlo con Importar ajustes.",
                "Налаштування збережено у файл:\n{0}\n\nНадішліть цей файл іншій людині — вона завантажить його через «Імпортувати налаштування»." } },
            { "importConfirm", new[] {
                "Replace your categories and options with the ones from this file?",
                "Zastąpić Twoje kategorie i opcje tymi z pliku?",
                "Ihre Kategorien und Optionen durch die aus dieser Datei ersetzen?",
                "Remplacer vos catégories et options par celles de ce fichier ?",
                "¿Reemplazar tus categorías y opciones por las de este archivo?",
                "Замінити ваші категорії та параметри тими, що у файлі?" } },
            { "imported", new[] { "Settings loaded.", "Wczytano ustawienia.", "Einstellungen geladen.", "Réglages chargés.", "Ajustes cargados.", "Налаштування завантажено." } },
            { "importBad", new[] {
                "This file doesn't contain Desktop Cleaner settings.",
                "Ten plik nie zawiera ustawień Sprzątacza Pulpitu.",
                "Diese Datei enthält keine Desktop-Aufräumer-Einstellungen.",
                "Ce fichier ne contient pas de réglages du Nettoyeur de bureau.",
                "Este archivo no contiene ajustes del Limpiador de escritorio.",
                "Цей файл не містить налаштувань Прибиральника." } },
            { "reportMenu", new[] { "Monthly report…", "Raport miesięczny…", "Monatsbericht…", "Rapport mensuel…", "Informe mensual…", "Місячний звіт…" } },
            { "reportTitle", new[] { "Cleaning report", "Raport porządków", "Aufräumbericht", "Rapport de rangement", "Informe de limpieza", "Звіт про прибирання" } },
            { "reportMoved", new[] { "Moved into \"{2}\": {0} ({1}).", "Przeniesiono do \"{2}\": {0} ({1}).", "Verschoben nach „{2}“: {0} ({1}).", "Déplacés dans « {2} » : {0} ({1}).", "Movidos a \"{2}\": {0} ({1}).", "Переміщено до «{2}»: {0} ({1})." } },
            { "reportMonth", new[] {
                "This month: tidied {0} ({1}), sent to Recycle Bin {2} ({3}).",
                "W tym miesiącu: uporządkowano {0} ({1}), do Kosza {2} ({3}).",
                "Diesen Monat: aufgeräumt {0} ({1}), in den Papierkorb {2} ({3}).",
                "Ce mois-ci : rangés {0} ({1}), mis à la corbeille {2} ({3}).",
                "Este mes: ordenados {0} ({1}), a la papelera {2} ({3}).",
                "Цього місяця: упорядковано {0} ({1}), у кошик {2} ({3})." } },
            { "undoThis", new[] { "Undo this", "Cofnij to", "Rückgängig machen", "Annuler", "Deshacer", "Скасувати це" } },
            { "colMonth", new[] { "Month", "Miesiąc", "Monat", "Mois", "Mes", "Місяць" } },
            { "colTidied", new[] { "Tidied", "Uporządkowane", "Aufgeräumt", "Rangés", "Ordenados", "Упорядковано" } },
            { "colRecycled", new[] { "To Recycle Bin", "Do Kosza", "In den Papierkorb", "À la corbeille", "A la papelera", "У кошик" } },
            { "statsEmpty", new[] { "No cleaning yet.", "Jeszcze nic nie sprzątano.", "Noch nichts aufgeräumt.", "Aucun rangement pour l'instant.", "Todavía no se ha limpiado nada.", "Ще нічого не прибирали." } },
            // ── added: folders, rules, largest files, empty folders ──
            { "changeMenu", new[] { "Change ▾", "Zmień ▾", "Ändern ▾", "Changer ▾", "Cambiar ▾", "Змінити ▾" } },
            { "folderDesktop", new[] { "Desktop", "Pulpit", "Desktop", "Bureau", "Escritorio", "Робочий стіл" } },
            { "folderDownloads", new[] { "Downloads", "Pobrane", "Downloads", "Téléchargements", "Descargas", "Завантаження" } },
            { "folderDocuments", new[] { "Documents", "Dokumenty", "Dokumente", "Documents", "Documentos", "Документи" } },
            { "folderProfile", new[] { "All my folders", "Wszystkie moje foldery", "Alle meine Ordner", "Tous mes dossiers", "Todas mis carpetas", "Усі мої папки" } },
            { "folderOther", new[] { "Other folder…", "Inny folder…", "Anderer Ordner…", "Autre dossier…", "Otra carpeta…", "Інша папка…" } },
            { "tidyDownloads", new[] { "Tidied Downloads", "Uporządkowane pobrane", "Aufgeräumte Downloads", "Téléchargements rangés", "Descargas ordenadas", "Упорядковані завантаження" } },
            { "tidyGeneric", new[] { "Tidied", "Uporządkowane", "Aufgeräumt", "Rangé", "Ordenado", "Упорядковане" } },
            { "autoFolders", new[] { "Folders to clean automatically and watch:", "Foldery do automatycznego sprzątania i pilnowania:", "Ordner für automatisches Aufräumen und Überwachung:", "Dossiers à ranger automatiquement et à surveiller :", "Carpetas para limpiar automáticamente y vigilar:", "Папки для автоприбирання та стеження:" } },
            { "rules", new[] { "Rules…", "Reguły…", "Regeln…", "Règles…", "Reglas…", "Правила…" } },
            { "rulesTitle", new[] { "Rules by name", "Reguły według nazwy", "Regeln nach Name", "Règles par nom", "Reglas por nombre", "Правила за назвою" } },
            { "ruleWords", new[] { "If the name contains", "Jeśli nazwa zawiera", "Wenn der Name enthält", "Si le nom contient", "Si el nombre contiene", "Якщо назва містить" } },
            { "ruleTarget", new[] { "Move to folder", "Przenieś do folderu", "In Ordner verschieben", "Déplacer vers le dossier", "Mover a la carpeta", "Перемістити до папки" } },
            { "rulesHint", new[] {
                "Rules come before categories. Separate several words with ; (e.g. faktura;invoice). * and ? work as wildcards. Use \\ for subfolders, e.g. Documents\\Invoices. Add a rule in the empty last row; to delete one, click the grey box at the start of its row and press Delete.",
                "Reguły mają pierwszeństwo przed kategoriami. Kilka słów oddziel średnikiem (np. faktura;invoice). Działają też * i ?. Podfoldery wpisuj z \\, np. Dokumenty\\Faktury. Nową regułę dodaj w pustym ostatnim wierszu; aby usunąć, kliknij szare pole na początku wiersza i naciśnij Delete.",
                "Regeln gehen vor Kategorien. Mehrere Wörter mit ; trennen (z. B. rechnung;invoice). * und ? sind Platzhalter. Unterordner mit \\ angeben, z. B. Dokumente\\Rechnungen. Neue Regel in der leeren letzten Zeile; zum Löschen das graue Feld am Zeilenanfang anklicken und Entf drücken.",
                "Les règles passent avant les catégories. Séparez plusieurs mots par ; (ex. facture;invoice). * et ? servent de jokers. Utilisez \\ pour les sous-dossiers, ex. Documents\\Factures. Ajoutez une règle dans la dernière ligne vide ; pour en supprimer une, cliquez sur la case grise au début de sa ligne et appuyez sur Suppr.",
                "Las reglas van antes que las categorías. Separa varias palabras con ; (p. ej. factura;invoice). * y ? funcionan como comodines. Usa \\ para subcarpetas, p. ej. Documentos\\Facturas. Añade una regla en la última fila vacía; para borrarla, haz clic en el cuadro gris al inicio de su fila y pulsa Supr.",
                "Правила мають перевагу над категоріями. Кілька слів розділяйте ; (напр. рахунок;invoice). Працюють * і ?. Підпапки вказуйте через \\, напр. Документи\\Рахунки. Нове правило додайте в порожньому останньому рядку; щоб видалити, клацніть сіре поле на початку рядка й натисніть Delete." } },
            { "ruleBadTarget", new[] {
                "\"{0}\" is not a valid folder. Use names like Documents\\Invoices.",
                "\"{0}\" nie jest poprawnym folderem. Wpisz np. Dokumenty\\Faktury.",
                "\"{0}\" ist kein gültiger Ordner. Verwenden Sie z. B. Dokumente\\Rechnungen.",
                "« {0} » n'est pas un dossier valide. Utilisez par ex. Documents\\Factures.",
                "\"{0}\" no es una carpeta válida. Usa por ejemplo Documentos\\Facturas.",
                "«{0}» — неправильна папка. Вкажіть, напр., Документи\\Рахунки." } },
            { "invoices", new[] { "Invoices", "Faktury", "Rechnungen", "Factures", "Facturas", "Рахунки" } },
            { "screenshots", new[] { "Screenshots", "Zrzuty ekranu", "Bildschirmfotos", "Captures d'écran", "Capturas de pantalla", "Знімки екрана" } },
            { "lookIn", new[] { "Look in:", "Szukaj w:", "Suchen in:", "Chercher dans :", "Buscar en:", "Шукати в:" } },
            { "search", new[] { "Search", "Szukaj", "Suchen", "Rechercher", "Buscar", "Шукати" } },
            { "bigMenu", new[] { "Largest files…", "Największe pliki…", "Größte Dateien…", "Fichiers les plus volumineux…", "Archivos más grandes…", "Найбільші файли…" } },
            { "bigTitle", new[] { "Largest files", "Największe pliki", "Größte Dateien", "Fichiers les plus volumineux", "Archivos más grandes", "Найбільші файли" } },
            { "bigFound", new[] {
                "The {0} largest files take up {1}. Tick files to move them to the Recycle Bin; double-click to show a file in its folder.",
                "Największe pliki ({0}) zajmują {1}. Zaznacz pliki, aby przenieść je do Kosza; kliknij dwukrotnie, aby pokazać plik w folderze.",
                "Die {0} größten Dateien belegen {1}. Dateien markieren, um sie in den Papierkorb zu verschieben; Doppelklick zeigt die Datei im Ordner.",
                "Les {0} plus gros fichiers occupent {1}. Cochez des fichiers pour les mettre à la corbeille ; double-cliquez pour afficher un fichier dans son dossier.",
                "Los {0} archivos más grandes ocupan {1}. Marca archivos para moverlos a la papelera; doble clic para mostrar un archivo en su carpeta.",
                "Найбільші файли ({0}) займають {1}. Позначте файли, щоб перемістити їх у кошик; двічі клацніть, щоб показати файл у папці." } },
            { "bigNone", new[] { "No files of 1 MB or more found.", "Nie znaleziono plików od 1 MB w górę.", "Keine Dateien ab 1 MB gefunden.", "Aucun fichier de 1 Mo ou plus trouvé.", "No se encontraron archivos de 1 MB o más.", "Файлів від 1 МБ не знайдено." } },
            { "emptyMenu", new[] { "Empty folders…", "Puste foldery…", "Leere Ordner…", "Dossiers vides…", "Carpetas vacías…", "Порожні папки…" } },
            { "emptyTitle", new[] { "Empty folders", "Puste foldery", "Leere Ordner", "Dossiers vides", "Carpetas vacías", "Порожні папки" } },
            { "emptyFound", new[] {
                "Empty folders found: {0}. Ticked ones go to the Recycle Bin.",
                "Znalezione puste foldery: {0}. Zaznaczone trafią do Kosza.",
                "Gefundene leere Ordner: {0}. Markierte kommen in den Papierkorb.",
                "Dossiers vides trouvés : {0}. Ceux qui sont cochés iront à la corbeille.",
                "Carpetas vacías encontradas: {0}. Las marcadas irán a la papelera.",
                "Знайдено порожніх папок: {0}. Позначені потраплять у кошик." } },
            { "emptyNone", new[] { "No empty folders found.", "Nie znaleziono pustych folderów.", "Keine leeren Ordner gefunden.", "Aucun dossier vide trouvé.", "No se encontraron carpetas vacías.", "Порожніх папок не знайдено." } },
        };

        public static string T(string key) { string[] v; return S.TryGetValue(key, out v) ? v[Lang] : key; }
        public static string F(string key, params object[] args) { return string.Format(T(key), args); }
        public static IEnumerable<string> All(string key) { return S[key]; }
    }
}
