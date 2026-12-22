# Vitrail

![Les widgets de Vitrail](docs/apercu.png)

Des widgets de bureau façon macOS pour Windows, en Liquid Glass. .NET 10, WPF, aucune dépendance tierce.

## Installer
1. Installer le [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64).
2. Télécharger `Vitrail.exe` depuis la [dernière version](https://github.com/Sk1lledForever/Vitrail/releases/latest) et le placer dans un dossier à vous, par exemple `Documents\Vitrail`.

Le fichier n'est pas signé : Windows peut afficher un avertissement au premier lancement.
Vitrail se met ensuite à jour seul (Réglages › Mises à jour pour le désactiver).

## Lancer
- Depuis les sources : `dotnet run -c Release`

## Utiliser
- **Ajouter** : galerie, choix de la taille, « Ajouter ». L'icône près de l'horloge rouvre la fenêtre.
- **Déplacer** : glisser le widget ; il s'aligne sur la grille.
- **Modifier** : clic droit, ou page « Mes widgets » (taille, matière, options, style propre au widget).
- **Retirer** : « Annuler » le rétablit avec son contenu ; ensuite, « Rétablir » dans le menu de l'icône, jusqu'à la fermeture de Vitrail.

## Personnaliser
Matières Auto, Clair, Sombre, Teinté, Transparent et Opaque ; teinte, accent, flou, réfraction, épaisseur du bord,
dispersion, reflets, saturation, arrondi, ombre, police et couleur du texte.

## Ajouter un widget
Sans coder : un fichier JSON, voir [WIDGETS.md](WIDGETS.md). En C# :
Créer une classe dérivée de `Widget` (`Build` construit, `Tick` rafraîchit), puis l'inscrire dans `WidgetCatalog.BuiltIn`.

## Options de ligne de commande
| Option | Effet |
|---|---|
| `--version` | Affiche la version |
| `--silent` | Démarre sans ouvrir la fenêtre |
| `--data <dossier>` | Autre dossier de réglages (par défaut `%APPDATA%\Vitrail`) |
| `--render <dossier>` | Produit des planches de contrôle sans toucher au bureau |
| `--only planches\|pages\|editeurs` | Avec `--render`, une partie seulement (à lancer en parallèle) |

## Publier une version
Augmenter `<Version>` dans `Vitrail.csproj`, enregistrer dans Git, puis `powershell -ExecutionPolicy Bypass -File release.ps1`.
Les Vitrail installés prennent la nouvelle version dans les six heures.
