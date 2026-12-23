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
