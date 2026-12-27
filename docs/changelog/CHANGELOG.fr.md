# Notes de publication

<p align="center">
  <a href="../../CHANGELOG.md">English</a> ・
  <a href="CHANGELOG.ja.md">日本語</a> ・
  <a href="CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="CHANGELOG.ko.md">한국어</a> ・
  <a href="CHANGELOG.de.md">Deutsch</a> ・
  <a href="CHANGELOG.es.md">Español</a> ・
  <b>Français</b> ・
  <a href="CHANGELOG.pt-BR.md">Português (Brasil)</a> ・
  <a href="CHANGELOG.ru.md">Русский</a> ・
  <a href="CHANGELOG.it.md">Italiano</a>
</p>

## v2.1.0

### Nouvelles fonctionnalités
- Ajout de l’affichage « Calendrier », qui présente vos fichiers par date (la vue par mois affiche pour chaque jour une miniature représentative et le nombre de fichiers, et la vue par année indique ce nombre par l’intensité de la couleur ; vous pouvez choisir la date de prise de vue, de création, de modification ou d’ajout)
- Ajout sur GitHub Releases d’une version avec programme d’installation, à installer en exécutant `Setup.exe` (le zip de la version Portable reste disponible)
- La Visionneuse web permet désormais de lire les archives et les PDF page par page (ils s’ouvrent à la dernière page lue, et le sens de lecture est au choix)
- La Visionneuse web permet désormais de parcourir les dossiers, les étiquettes et les albums, et de filtrer par classement ou avec les filtres enregistrés dans l’application
- La Visionneuse web permet désormais de lancer un diaporama de photos et de consulter des informations comme la date de prise de vue, les étiquettes et le classement
- La Visionneuse web permet désormais de reprendre les vidéos là où vous les avez arrêtées dans l’application, de changer la vitesse de lecture et d’effectuer des sauts de 10 secondes
- Il est désormais possible de voir les appareils ayant récemment utilisé la Visionneuse web et de les déconnecter un par un (la déconnexion est disponible lorsque « Exiger un code PIN » est activé)

### Améliorations
- Dans la Visionneuse web, les photos suivent désormais le doigt lors du balayage et peuvent être agrandies en écartant les doigts ou en touchant deux fois l’écran ; le passage à la photo précédente ou suivante est aussi plus rapide
- La Visionneuse web conserve désormais la recherche et les filtres après une actualisation, et la liste se place sur le dernier fichier consulté lorsque vous le fermez
- La Visionneuse web reste désormais connectée après un redémarrage de l’application (après 30 jours sans utilisation, il faut se reconnecter)
- Le PC ne se met plus automatiquement en veille pendant la consultation avec la Visionneuse web (désactivable avec « Garder le PC actif pendant la consultation »)
- Les modifications des onglets, des conditions de recherche et des paramètres sont désormais enregistrées automatiquement pendant l’utilisation, ce qui limite les pertes si l’application se ferme de façon inattendue
- Pour les nouvelles installations, les extensions cibles comprennent désormais WebP, PSD et les formats RAW des principaux appareils photo (si vous effectuez la mise à jour depuis une version antérieure, ajoutez-les aux extensions cibles dans les paramètres)
- L’ouverture de la Gestion des dossiers affiche désormais immédiatement les paramètres du premier dossier

### Corrections de bogues
- Correction de problèmes avec les fichiers TIFF et RAW d’appareil photo, dont certaines informations comme la date de prise de vue ou l’appareil photo ne pouvaient pas être lues, et dont les dimensions ou la miniature étaient incorrectes ou qui provoquaient une erreur de lecture (« Réanalyser » permet de corriger les fichiers déjà ajoutés ; régénérez les miniatures séparément)
- Correction d’un problème de la Visionneuse web où il était impossible d’avancer à partir du dernier fichier pendant le chargement de la suite de la liste
- Correction d’un problème de la Visionneuse web où le chargement était relancé sans pause lorsque la liste ne pouvait pas être chargée

## v2.0.0

### Nouvelles fonctionnalités
- Ajout de neuf langues d’affichage : chinois simplifié, chinois traditionnel, coréen, allemand, espagnol, français, portugais (Brésil), russe et italien (11 langues au total avec le japonais et l’anglais)
- Ajout de la « Visionneuse web », qui permet de parcourir la bibliothèque dans le navigateur d’un téléphone ou d’une tablette du même réseau local (connexion par code QR, recherche, tri et conversion des vidéos que le navigateur ne peut pas lire ; un code PIN et le HTTPS peuvent aussi être configurés)
- Ajout de « Comparer côte à côte », qui permet de comparer 2 à 4 images avec un zoom et un déplacement synchronisés
- Les conditions de recherche peuvent désormais être combinées avec OR, et les correspondances peuvent être exclues
- Ajout des albums intelligents, qui enregistrent les conditions de recherche et affichent les derniers résultats à chaque ouverture
- Les étiquettes peuvent désormais être placées sous une étiquette parente (une recherche sur l’étiquette parente trouve aussi les fichiers portant ses étiquettes enfants)
- Ajout d’une liste « Étiquette » dans le volet gauche, pour rechercher immédiatement avec l’étiquette sélectionnée
- La recherche porte désormais aussi sur des informations comme la date de prise de vue, l’appareil photo et l’objectif, et le tri et le regroupement peuvent se faire par date de prise de vue et par durée
- Les boutons Précédent et Suivant de la souris ou `Alt+←` / `Alt+→` permettent désormais de parcourir l’historique de recherche
- Le classement peut désormais être attribué avec les touches numériques (`1`–`5` pour classer, `0` pour retirer le classement)
- Les fichiers peuvent désormais être renommés (`F2`), déplacés au sein des dossiers ajoutés et déplacés vers la Corbeille depuis l’application
- Le glisser-déposer permet désormais d’ajouter des fichiers à un album, de leur attribuer une étiquette, d’en ajouter depuis l’Explorateur de fichiers et de les transmettre à d’autres applications
- Les fichiers et les images peuvent désormais être copiés depuis le menu contextuel
- Un onglet peut désormais être détaché dans une nouvelle fenêtre ou déplacé vers une autre fenêtre en le faisant glisser
- La visionneuse de détails permet désormais de zoomer et de se déplacer dans les images, de passer en plein écran (`F11`), d’aller au fichier précédent ou suivant (`←` / `→`) et de lancer un diaporama (`F5`)
- La visionneuse de détails permet désormais de tourner une à une les pages des PDF et les images contenues dans les archives
- Ajout au lecteur vidéo de la vitesse de lecture, des sauts de 10 secondes, de la lecture en boucle, de la répétition d’un passage et du choix de la piste audio et des sous-titres
- La lecture des vidéos de 5 minutes ou plus peut désormais reprendre à la dernière position (désactivable dans les paramètres)
- Dans la grille, un aperçu sans son est désormais lu au survol d’une vidéo avec la souris (désactivable dans les paramètres)
- Ajout de « Lire à partir de la position de la miniature » au menu contextuel des vidéos, qui lance la lecture à partir de la scène utilisée pour la miniature. Pour les PDF et les archives, choisissez « Afficher à partir de la page de la miniature » ; les programmes externes qui acceptent une position de départ peuvent être ouverts de la même façon (non disponible pour les miniatures créées avec la v1.2.0 ou une version antérieure ; pour l’utiliser, régénérez la miniature)
- Prise en charge des archives 7z et RAR (si vous effectuez la mise à jour depuis une version antérieure, ajoutez-les aux extensions cibles dans les paramètres)
- La carte permet désormais de lister les fichiers de la zone affichée et de définir l’emplacement des fichiers qui n’en ont pas (l’emplacement est enregistré uniquement dans la bibliothèque, vos fichiers ne sont pas modifiés)
- Ajout des « Statistiques », qui indiquent notamment le nombre et la taille des fichiers par type, les années de prise de vue et les étiquettes les plus utilisées
- Ajout de « Maintenance », qui permet de sauvegarder et de restaurer la base de données
- Ajout de la « Console de journalisation », qui permet de consulter et de copier le détail des erreurs

### Améliorations
- La licence passe de la MIT License à la GNU General Public License v3.0 (les versions jusqu’à la v1.2.0 restent sous MIT License)
- Renouvellement du format d’enregistrement de la bibliothèque (au premier démarrage, une sauvegarde est créée, puis la bibliothèque est mise à jour automatiquement ; une fois mise à jour, elle ne peut plus être ouverte avec la v1.2.0 ou une version antérieure)
- Le volet gauche et le volet de détails peuvent désormais être masqués (`Ctrl+B` / `Ctrl+Maj+B`), et le tri, le regroupement et les filtres restent accessibles dans une fenêtre étroite
- La position et la taille des fenêtres sont désormais mémorisées et rétablies à la prochaine ouverture
- Lorsque plusieurs fichiers sont sélectionnés, le volet de détails affiche désormais les totaux, les plages et le nombre de fichiers par valeur
- La recherche de doublons permet désormais de comparer côte à côte les miniatures et les informations pour choisir les fichiers à conserver
- Les conditions de la zone de recherche sont désormais plus faciles à distinguer, et la taille des fichiers peut être saisie avec une unité, par exemple « 400MB »
- Les fichiers des groupes de dossiers n’apparaissent plus un à un dans les résultats de recherche (réglable avec « Afficher le contenu des groupes de dossiers »)
- La régénération des miniatures se poursuit désormais après la fermeture de la fenêtre et peut utiliser la même scène ou la même page que la miniature actuelle (les miniatures créées avec la v1.2.0 ou une version antérieure sont recréées comme lors de l’ajout du fichier, même si vous aviez choisi vous-même la scène ou l’image)
- Les fichiers illisibles sont désormais ajoutés eux aussi et signalés comme tels
- Il est désormais possible de choisir, pour chaque dossier, s’il doit être analysé automatiquement au démarrage
- Accélération du chargement des listes, de l’ajout de fichiers, de la modification groupée du classement et de l’affichage dans la visionneuse de détails, et réduction de l’utilisation de la mémoire
- La progression des tâches en arrière-plan est désormais plus lisible, et ces tâches sont arrêtées proprement à la fermeture de l’application
- Amélioration de l’utilisation au clavier seul et de la lecture par les lecteurs d’écran, et ajout d’explications pour les éléments difficiles à comprendre
- Les dates, les nombres, les tailles de fichier et les notes de publication de la notification de mise à jour s’adaptent désormais à la langue d’affichage

### Corrections de bogues
- Correction d’un problème de la version Portable où la mise à jour de l’application supprimait les données de la bibliothèque si leur emplacement était indiqué par un chemin relatif comme `--base data`. Il est impossible de l’éviter lors d’une mise à jour depuis la v1.2.0 : avant la mise à jour, quittez l’application et déplacez l’emplacement situé dans le dossier `current` (`current\data` dans le cas de `--base data`) au même endroit que `Update.exe`
- Correction de problèmes de la version Portable où une mise à jour pouvait être annoncée comme réussie alors qu’elle avait échoué, et où le fait de relancer l’application avec une mise à jour en attente forçait la fermeture de l’application en cours d’exécution
- Correction d’un problème où, si des filtres étaient enregistrés, les onglets ouverts après la fermeture d’un autre onglet étaient vides
- Correction d’un problème où les paramètres pouvaient revenir à leurs valeurs initiales si leur fichier ne pouvait pas être lu au démarrage
- Correction d’un problème où un fichier au contenu différent pouvait être pris pour un fichier déplacé, si bien que les étiquettes et le classement étaient attribués au mauvais fichier
- Correction de problèmes où l’application se figeait lors de la suppression d’une condition de recherche avec `Retour arrière` et où un nombre saisi devenait 0 avec la touche `Enter`
- Correction d’un problème où les fichiers sans classement n’étaient pas trouvés lorsqu’un classement de 0 était indiqué dans la recherche ou dans un filtre
- Correction d’un problème où les fichiers des sous-dossiers n’étaient pas trouvés lors d’une recherche dans un dossier choisi parmi les suggestions ou situé à la racine d’un lecteur
- Correction d’un problème où les vidéos et les photos prises en mode portrait pouvaient être ajoutées en mode paysage (« Réanalyser » permet de corriger les fichiers déjà ajoutés)
- Correction de problèmes où la création d’une étiquette ne se distinguant d’une autre que par les majuscules et les minuscules provoquait une erreur, où l’ajout d’étiquettes échouait en cas de modification simultanée dans un autre onglet et où le nombre d’utilisations des étiquettes n’était pas à jour
- Correction d’un problème où les programmes externes configurés pour les groupes de dossiers étaient perdus au redémarrage de l’application
- Correction d’un problème où l’échec d’une opération effectuée depuis la liste pouvait ne donner lieu à aucun message
- Correction de problèmes où les fenêtres s’ouvraient trop petites sur les écrans à mise à l’échelle élevée, où les étoiles du classement étaient coupées dans l’affichage en liste et où le sélecteur du volet gauche restait affiché en anglais
- Atténuation d’un problème où l’utilisation de la mémoire ne cessait d’augmenter lors de recherches répétées ou d’ouvertures et de fermetures répétées de fenêtres comme les paramètres

## v1.2.0

### Nouvelles fonctionnalités
- Ajout du regroupement, qui affiche les médias par groupes (avec une liste des groupes repliable faisant office de sommaire, un bouton pour atteindre un groupe et un classement plus fin par résolution et par taille de fichier)
- Ajout des mises à jour depuis l’application (pour la version Portable et la version Microsoft Store, avec recherche périodique, possibilité d’ignorer une version et notification du résultat)
- Ajout de raccourcis clavier pour les actions courantes (`Enter` pour ouvrir, `Suppr` pour supprimer de la base de données, `Ctrl+F` pour atteindre la zone de recherche, `Ctrl+T` pour ouvrir un nouvel onglet, `Ctrl+W` pour fermer un onglet)
- La couleur d’accentuation de l’application peut désormais être choisie dans les paramètres
- Les miniatures peuvent désormais être générées en taille d’origine (haute résolution) et pour plusieurs types de médias à la fois
- L’ordre des options de filtre, de tri et de regroupement peut désormais être modifié
- Ajout d’une option pour masquer le bouton Fermer des onglets
- Le volume et l’état muet sont désormais conservés lors de la lecture des vidéos
- L’état développé des arborescences de dossiers et d’albums est désormais enregistré et restauré pour chaque onglet

### Améliorations
- Refonte de l’ensemble de l’application (onglets intégrés à la barre de titre, menu réuni dans un seul bouton, tri, regroupement et filtres placés dans la même barre d’outils que la zone de recherche, présentation et ergonomie améliorées pour le volet de détails, l’affichage en liste, les cartes de la grille, la barre d’état, l’arborescence des dossiers, les étiquettes et les paramètres)
- Les modifications apportées aux paramètres, au volet de détails et à la gestion des filtres, des tris et des regroupements sont désormais toutes appliquées immédiatement et enregistrées automatiquement
- Ajout d’un message lorsque la recherche ne donne aucun résultat et affichage uniformisé des fichiers introuvables dans toutes les vues
- Amélioration de l’utilisation au clavier, de l’accessibilité avec les lecteurs d’écran et de la lisibilité dans les thèmes à contraste élevé
- Lorsque l’application est affichée en japonais, les éléments menant aux paramètres de langue comportent désormais aussi leur nom en anglais, afin de les trouver plus facilement
- Amélioration de la vitesse de démarrage et de fermeture, de la mémoire utilisée lors de l’ajout d’images, du regroupement des repères sur la carte et de la mise à jour de l’arborescence des dossiers pendant une analyse
- Les tâches en arrière-plan ont désormais des priorités : l’ajout de fichiers, la mise à jour des métadonnées et la prise en compte des modifications de fichiers passent en premier, même pendant l’analyse des dossiers ou la recherche de doublons
- Renforcement de la stabilité et de la protection des données (sauvegarde automatique de la base de données avant une mise à jour, enregistrement plus sûr des fichiers de paramètres et d’état avec mise à l’écart automatique en cas de corruption, suppression automatique des miniatures inutilisées, notification en cas d’échec d’une opération)
- Lors de l’envoi de commentaires, les journaux ne sont plus joints par défaut et les noms d’utilisateur présents dans leurs chemins sont masqués
- Ajout d’une taille minimale pour la fenêtre

### Corrections de bogues
- Correction d’un problème où, après un changement de langue, un seul redémarrage ne suffisait pas à mettre à jour tous les textes
- Correction d’un problème où l’arborescence des dossiers se repliait lors de l’actualisation de la liste des fichiers
- Correction de problèmes liés à la lecture des métadonnées des vidéos et des images, aux proportions des miniatures de PDF, aux PDF illisibles et à l’ajout de fichiers qui s’arrêtait lorsque le traitement d’une vidéo ne répondait plus
- Correction de problèmes où les étiquettes créées dans le volet de détails n’étaient pas appliquées aux fichiers sélectionnés, où les étiquettes affichées n’étaient pas à jour et où elles étaient ajoutées en double avec la touche Enter
- Correction de problèmes liés à l’ordre des groupes, aux éléments restant dans leur ancien groupe après une modification et aux éléments en double ou manquants lors du chargement de la suite
- Correction de problèmes liés à la précision de la recherche de doublons, aux conditions de recherche non mises à jour après le renommage ou la suppression d’un album et aux conditions de tri ou noms d’étiquettes en double
- Correction de problèmes liés à la surveillance des dossiers qui ne reprenait pas après la déconnexion d’un lecteur ou une erreur, à l’indicateur d’analyse des dossiers imbriqués et à l’analyse interrompue par l’échec de certains dossiers
- Correction des repères absents dans les zones de la carte traversant la ligne de changement de date, des plantages à l’ouverture de fichiers inaccessibles ou à la fermeture des paramètres pendant une saisie, des fenêtres vides et de nombreux autres problèmes de stabilité et de traduction

## Versions antérieures

Pour la version v1.1.1 et les versions antérieures, consultez les notes de publication en [anglais](../../CHANGELOG.md) ou en [japonais](CHANGELOG.ja.md).
