<p align="center">
  <img src="../../MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="../../README.md">English</a> ・
  <a href="README.ja.md">日本語</a> ・
  <a href="README.zh-Hans.md">简体中文</a> ・
  <a href="README.zh-Hant.md">繁體中文</a> ・
  <a href="README.ko.md">한국어</a> ・
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <b>Français</b> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Site web</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck : parcourir une photothèque, l’affiner avec une recherche par étiquette et ouvrir une photo" />
</p>

---

MediaDeck est un gestionnaire de médias gratuit et open source pour Windows. Indiquez-lui les dossiers où se trouvent déjà vos photos, vidéos, PDF et fichiers ZIP, et il crée sur votre PC une bibliothèque rapide et facile à explorer. Ajoutez des étiquettes à votre façon, filtrez par résolution, classement ou date, voyez sur une carte où vos photos ont été prises et gardez la bibliothèque en ordre quand les fichiers changent, même avec des dizaines de milliers d’éléments.

## Pourquoi MediaDeck ?

- **Vos fichiers restent où ils sont.** MediaDeck se contente de lire les dossiers que vous ajoutez. Rien n’est importé, copié ni envoyé en ligne, et la bibliothèque (base de données et miniatures) reste sur votre PC.
- **Rapide, même avec d’immenses bibliothèques.** Les résultats s’affichent pendant le chargement : le défilement et la recherche ne se figent pas, que vous ayez 500 ou 50 000 fichiers.
- **Cherchez comme vous pensez.** Saisissez une étiquette, un dossier, un album ou un lieu, ou comparez des propriétés comme `prop.Width >= 3840` ou `prop.Rate > 3`, et combinez-les librement.
- **Des étiquettes qui comprennent les variantes.** Donnez à une étiquette une prononciation et des alias (par exemple « Mont Fuji », « Fujisan », « 富士山 ») : chacun permet de la retrouver.
- **Tout au même endroit.** Photos (y compris RAW et HEIF), vidéos, PDF et archives ZIP se côtoient dans la même bibliothèque.
- **Gratuit et open source** sous GNU General Public License v3.0, avec une interface en 11 langues.

## Fonctionnalités

### Une recherche qui suit votre rythme

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Barre de recherche avec une étiquette et la boîte de dialogue de création d’une condition prop. (Rate ≥ 3)" />

- Les conditions de recherche deviennent des éléments à combiner : étiquettes, dossiers, albums, lieux et mots clés.
- Les conditions d’une même ligne sont combinées par AND ; les lignes ajoutées avec « + OR » le sont par OR. Cliquez avec le bouton droit sur une condition (ou saisissez un mot commençant par `-`) pour exclure les résultats correspondants.
- Commencez par `prop.` pour comparer la résolution, la taille, le classement, les dates, le type de média, etc.
- Enregistrez des filtres et des tris comme préréglages et passez de l’un à l’autre en un clic.
- Enregistrez la recherche actuelle comme album intelligent : il figure dans l’arborescence des albums et affiche les derniers résultats à chaque ouverture.

### Des étiquettes avec prononciation et alias

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Recherche suggérant l’étiquette Mt. Fuji, à côté de la gestion des étiquettes affichant sa prononciation et ses alias" />

- Classez les étiquettes par catégorie et donnez à chacune une prononciation et autant d’alias que vous le souhaitez.
- Placez des étiquettes sous une étiquette parente (par exemple Animal > Chat). Une recherche ou un filtre sur l’étiquette parente trouve aussi les fichiers portant ses étiquettes enfants.
- Ajoutez des étiquettes à plusieurs fichiers à la fois depuis le volet de détails, avec des suggestions pendant la saisie.
- Attribuez un classement et des notes aux fichiers, puis utilisez-les dans vos recherches.
- Importez les classements et mots clés attribués à vos photos dans Lightroom, digiKam, etc., lus dans les images et dans les fichiers `.xmp`. Vous vérifiez d’abord ce qui sera ajouté, et les fichiers d’origine ne sont jamais modifiés.

### Voyez où vos photos ont été prises

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Vue Carte avec les photos regroupées par emplacement" />

- Les données de localisation sont lues automatiquement dans vos photos.
- Les photos proches sont regroupées, puis se séparent quand vous zoomez.
- Recherchez par adresse ou par nom de lieu.
- Affichez la liste de tout ce qui se trouve dans la zone actuelle de la carte.
- Définissez l’emplacement des photos qui n’en ont pas en cliquant avec le bouton droit sur la carte. Il est enregistré uniquement dans la bibliothèque ; vos fichiers ne sont pas modifiés.

### Regroupez votre bibliothèque et accédez directement à un groupe

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Grille regroupée par dossier avec une liste de groupes réductible sur le côté" />

- Regroupez par date, dossier, résolution, taille de fichier, classement, etc.
- Une liste de groupes réductible permet d’accéder à n’importe lequel d’entre eux dans les grandes bibliothèques.

### Travaillez par onglets, avec la vue de votre choix

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Plusieurs onglets dans la barre de titre, avec la vue Liste et le volet de détails" />

- Vues Grille, Liste, Détails, Carte et Calendrier, interchangeables à tout moment.
- Des onglets et plusieurs fenêtres, comme dans un navigateur web. Chaque onglet conserve sa recherche, son tri et sa disposition.
- Visionneuses intégrées pour les images, les vidéos et les PDF, ou ouverture dans l’application de votre choix.
- Sélectionnez 2 à 4 images et choisissez « Comparer côte à côte » dans le menu contextuel pour les comparer avec un zoom et un déplacement synchronisés. Sans quitter la comparaison, vous pouvez les classer, leur ajouter des étiquettes ou retirer les candidates une par une jusqu’à la dernière.
- Commencez directement à la miniature : lisez une vidéo à partir de l’instant montré par sa miniature, ou ouvrez un PDF ou une archive à la page utilisée pour celle-ci. Les programmes externes qui acceptent une position de départ peuvent en faire autant.
- Survolez simplement une vidéo dans la grille pour en lire un aperçu sans le son. Vous pouvez désactiver cette option dans les paramètres.

### Parcourez depuis votre téléphone ou votre tablette

- Démarrez la « Visionneuse web » depuis le menu et scannez le code QR. Votre bibliothèque s’ouvre dans le navigateur, sans application à installer sur l’appareil.
- Recherchez avec des suggestions d’étiquettes et de dossiers, changez le tri et regardez photos et vidéos.
- Les formats que les navigateurs ne peuvent pas afficher, comme HEIC, RAW, MKV et WMV, sont convertis à la volée.
- Seuls les appareils du même réseau local peuvent se connecter. Vous pouvez aussi exiger un code PIN et activer HTTPS. N’utilisez cette fonction que sur un réseau de confiance, comme celui de votre domicile.

### Gardez la bibliothèque en ordre

| Recherche de doublons | Confirmation de synchronisation des fichiers |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Recherche de doublons affichant des fichiers identiques" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Fenêtre listant les fichiers déplacés ou supprimés en dehors de MediaDeck" /> |

- Trouvez les fichiers identiques, même si leurs noms diffèrent.
- Les fichiers déplacés, renommés ou supprimés dans l’Explorateur de fichiers sont détectés, et vous choisissez les modifications à appliquer.
- Choisissez n’importe quelle image d’une vidéo comme miniature, ou régénérez les miniatures par lot.
- Dans « Statistiques », consultez le nombre et la taille par type, les photos par année et les étiquettes les plus utilisées. Cliquez sur un élément, comme les fichiers sans étiquette, pour lancer la recherche.

### Parfaitement intégré à Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck avec les thèmes clair et sombre et différentes couleurs d’accentuation" />

- Design Fluent avec thèmes clair et sombre, et couleur d’accentuation au choix.
- Disponible en anglais, japonais, chinois simplifié, chinois traditionnel, coréen, allemand, espagnol, français, portugais du Brésil, russe et italien.
- Mise à jour depuis l’application (versions Microsoft Store et portable).

## Fichiers pris en charge

| Type | Formats |
| --- | --- |
| Images | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm, etc. (WebP, PSD et RAW ne font partie des extensions cibles que pour les nouvelles installations, les utilisateurs existants doivent donc les ajouter dans les paramètres) |
| Vidéos | MP4, MKV, AVI, MOV, WebM, WMV et les autres formats lisibles par FFmpeg |
| PDF | Aperçu des pages et miniatures |
| Archives | ZIP, 7z, RAR (une image contenue dans l’archive sert de miniature ; 7z et RAR ne font partie des extensions cibles que pour les nouvelles installations, les utilisateurs existants doivent donc les ajouter dans les paramètres) |

## Prise en main

**Configuration requise :** Windows 10 version 1809 ou ultérieure, ou Windows 11.

1. **Installez** MediaDeck depuis le [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), ou téléchargez le dernier zip depuis [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) et extrayez-le.
2. **Ajoutez vos dossiers** dans la « Gestion des dossiers ». MediaDeck les analyse en arrière-plan et vous pouvez commencer à les parcourir aussitôt.
3. **Recherchez, étiquetez et explorez.** Saisissez du texte dans la barre de recherche, ajoutez des étiquettes depuis le volet de détails ou passez à la vue Carte.

## Raccourcis clavier

| Touche | Action |
| --- | --- |
| `Enter` | Ouvrir le fichier sélectionné |
| `F2` | Renommer le fichier sélectionné (le classement et les étiquettes sont conservés) |
| `Suppr` | Retirer les fichiers sélectionnés de la bibliothèque (les fichiers eux-mêmes sont conservés) |
| `Ctrl+F` | Accéder à la barre de recherche |
| `Ctrl+T` | Nouvel onglet |
| `Ctrl+W` | Fermer l’onglet |
| `Ctrl+B` | Afficher ou masquer le volet gauche |
| `Ctrl+Maj+B` | Afficher ou masquer le volet de détails |
| `Enter` / `Ctrl+Enter` | Rechercher uniquement la valeur sélectionnée dans le volet gauche, etc. / l’ajouter aux conditions de recherche (clic / Ctrl+clic fonctionnent aussi) |
| `Alt+←` / `Alt+→` | Reculer / avancer dans l’historique de recherche |
| `←` / `→` | Fichier précédent / suivant dans la visionneuse de détails |
| `Maj+←` / `Maj+→` | Reculer / avancer de 5 secondes dans une vidéo dans la visionneuse de détails |
| `F11` | Aperçu en plein écran dans la visionneuse de détails (`F11` ou `Échap` pour quitter) |
| `F5` | Diaporama à partir du fichier actuel dans la visionneuse de détails (`Espace` pour mettre en pause, `Échap` pour quitter) |
| `PageUp` / `PageDown` | Tourner les pages d’un PDF ou d’une archive ZIP / 7z / RAR dans la visionneuse de détails (la molette de la souris fonctionne aussi) |
| `←` / `→` | Changer l’image à classer et à étiqueter dans la vue de comparaison (`Échap` pour fermer) |
| `Échap` | Revenir à la liste depuis un fichier ouvert dans MediaDeck (les touches de la visionneuse de détails y fonctionnent aussi) |
| `1`–`5` / `0` | Classer les fichiers sélectionnés / les remettre sans classement dans la grille, la liste, la visionneuse de détails (y compris en plein écran et en diaporama) et la vue de comparaison (le pavé numérique fonctionne aussi) |
| `F1` | Ouvrir la liste des raccourcis clavier |
| `Ctrl+,` | Ouvrir les paramètres |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | Passer à l’un des huit premiers onglets en partant de la gauche / au dernier onglet |
| `Ctrl+Maj+1`–`Ctrl+Maj+5` | Changer d’affichage (dans l’ordre des boutons en bas à droite) |
| `Ctrl+R` | Relancer la recherche avec les conditions actuelles |
| `Ctrl++` / `Ctrl+-` | Miniatures plus grandes / plus petites |
| `Maj+Suppr` | Déplacer vers la Corbeille |
| `Ctrl+C` / `Ctrl+Maj+C` | Copier les fichiers / copier les chemins des fichiers |
| `Ctrl+E` | Ouvrir le dossier |
| `Ctrl+M` | Déplacer vers un autre dossier |
| `Ctrl+D` | Comparer côte à côte |
| `F` | Ajouter aux favoris / retirer des favoris |
| `Espace` | Lire / mettre en pause la vidéo (pendant un diaporama, mettre en pause / reprendre le diaporama) |
| `M` | Couper / rétablir le son de la vidéo |
| `,` / `.` | Reculer / avancer d’une image dans une vidéo |

## Paramètres et options de ligne de commande

Les paramètres sont créés au premier lancement et modifiables dans l’application : dossiers et types de fichiers analysés, nombre d’éléments par chargement, programmes externes par type de média (par exemple VLC), affichage et taille des miniatures, couleur d’accentuation et langue d’affichage. Les fichiers s’ouvrent dans MediaDeck, sauf si un programme externe est défini par défaut pour le type de média.

Pour placer la bibliothèque dans un dossier précis (les paramètres, les fichiers d’état, les miniatures et la base de données y sont enregistrés), lancez MediaDeck avec `--base` :

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

Les formes `--base <path>`, `--base=<path>` et `/base:<path>` sont toutes acceptées.

## Commentaires

Vous avez trouvé un bogue ou vous avez une idée ? Envoyez vos commentaires depuis l’application ou ouvrez une [issue](https://github.com/xm-i/MediaDeck/issues).

## Licence

MediaDeck est publié sous [GNU General Public License v3.0](../../LICENSE) (GPL-3.0-only). Le code source de chaque version est disponible dans ce dépôt et via ses [étiquettes de version](https://github.com/xm-i/MediaDeck/tags).

Les versions jusqu’à la v1.2.0 incluse ont été publiées sous MIT License et restent sous cette licence.

Les bibliothèques utilisées par MediaDeck et leurs licences sont répertoriées dans [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Les photos et vidéos d’exemple visibles dans les captures d’écran proviennent de [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 ou domaine public). Les auteurs et les licences figurent dans [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Développement

Les technologies, la structure du projet et les instructions de compilation se trouvent dans le [README en anglais](../../README.md#development). Les règles destinées aux contributeurs et aux assistants IA se trouvent dans [AGENTS.md](../../AGENTS.md) (en japonais).
