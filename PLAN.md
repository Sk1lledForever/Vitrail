# Vitrail : plan

**Idée** : des widgets façon macOS posés sur le bureau Windows, dont le verre réfracte réellement le fond d'écran.

| Couche | Rôle | Dossier |
|---|---|---|
| Glass | Styles, forme « squircle », flou, réfraction (Snell), dispersion, reflets, ombre | `Glass/` |
| Core | Réglages JSON, fond d'écran par écran, API Windows, démarrage automatique | `Core/` |
| Widgets | Une classe par widget + un registre (`WidgetCatalog`) | `Widgets/` |
| Widgets personnels | Widgets en JSON : définition, liaisons, sources (web, fichier, heure, système, Discord), rechargement à chaud | `Widgets/Custom/` |
| Views | Fenêtre de widget ; fenêtre principale (`MainWindow`), pages (`Pages`), éditeur de style, contrôles partagés (`Controls`) | `Views/` |

## Choix techniques
- **.NET 10 + WPF** : fenêtres transparentes par pixel, thème Fluent intégré, aucun paquet tiers.
- **Verre calculé à partir du fond d'écran** : l'image si le fond est fixe (aucun coût au repos), la fenêtre de Wallpaper Engine ou Lively s'il est animé (cadence réglable, pause si les widgets sont recouverts).
- **Widgets derrière les fenêtres**, remontés quand on affiche le bureau (Win+D).
- **Style global + style propre à chaque widget** si on le souhaite.

## Matières
Auto (suit Windows), Clair, Sombre, Teinté, Transparent (clear), Opaque.

## Pistes pour la suite
- Page « Créer » (éditeur visuel), partage de widgets avec liste des accès demandés, salon vocal Discord, installeur signé.
