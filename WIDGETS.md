# Créer un widget

Un widget est un dossier contenant un fichier `widget.json`, dans `%APPDATA%\Vitrail\widgets\`.
Galerie › **Mes créations** ouvre ce dossier et y place un exemple s'il est vide. Vitrail relit le fichier à chaque enregistrement ;
en cas d'erreur, le widget affiche la ligne à corriger.

```json
{
  "name": "Bitcoin",
  "description": "Cours en euros",
  "sizes": ["S"],
  "options": [{ "key": "coin", "label": "Monnaie", "type": "choice", "default": "BTC", "choices": ["BTC", "ETH"] }],
  "sources": { "api": { "type": "http", "url": "https://api.coinbase.com/v2/prices/{option.coin}-EUR/spot", "every": 120 } },
  "sample": { "api": { "data": { "amount": "60000" } } },
  "layout": { "type": "column", "children": [
    { "type": "text", "text": "{option.coin}", "weight": "bold", "color": "AccentText" },
    { "type": "text", "text": "{api.data.amount|#,0} €", "size": 26 }
  ] }
}
```

## Fichier
`name` (obligatoire), `description`, `glyph` (code Segoe Fluent Icons), `category`, `sizes` (`S`, `M`, `L`), `options`, `sources`,
`sample` (données de l'aperçu), `layout`, et `layouts` pour un contenu propre à une taille (`{ "S": …, "L": … }`).
Types d'option : `text`, `choice`, `bool`, `folder`, `date`.

## Sources
| `type` | Champs disponibles | Réglages |
|---|---|---|
| `http` | Le JSON renvoyé par le site | `url`, `every` (300 s, 30 au moins) |
| `file` | Le JSON du fichier, ou `text` pour les autres | `path` complet, `every` (10 s) |
| `time` | `now` | `every` |
| `system` | `cpu`, `memory`, `disk`, `battery` (de 0 à 1), `memoryUsed`, `memoryTotal`, `diskFree` (Go), `plugged` | `every` |
| `discord` | `running`, `known`, `unread`, `dot`, `access`, `recent` (`from`, `text`, `at`) | `every` (4 s) |

Limites : 2 Mo par lecture. Dans `url`, seules les options sont remplacées. Un clic n'ouvre que des liens `https`, `http` ou `discord`.

## Données dans un texte
`{source.champ.0.nom}`, avec un format .NET facultatif : `{api.prix|0.00}`, `{time.now|HH:mm}`, `{pc.cpu|0 %}`, `{x.nom|upper}`.

## Blocs
| `type` | Champs |
|---|---|
| `text` | `text`, `size`, `weight` (`light`, `medium`, `semibold`, `bold`), `wrap` |
| `icon` | `glyph`, `size` |
| `image` | `url`, `size`, `radius` |
| `ring`, `bar`, `spark` | `value`, `max` (1 par défaut), `size` ; `ring` accepte des `children` au centre |
| `button` | `glyph`, `text` (infobulle), `click` |
| `list` | `items`, `limit`, `gap`, `template` (données dans `item`) |
| `row`, `column` | `children`, `gap` |
| `grid` | `children`, `columns` |
| `spacer` | `size`, ou `grow` |

Pour tous : `if` (`a.b`, `!a.b`, `a.b > 0`), `margin`, `align`, `valign` (`start`, `center`, `end`, `stretch`), `grow` (part de la place restante),
`click` (`{ "open": "https://…" }` ou `{ "refresh": true }`). `color` : `Fg`, `Fg2`, `Fg3`, `Accent`, `AccentText` ou `#RRVVBB`.

## Discord
Aucun jeton ni mot de passe : Vitrail lit la pastille de Discord dans la barre des tâches et ses notifications Windows, sur ce PC.
- La fenêtre de Discord doit être ouverte ou réduite, pas seulement dans la zone de notification. Windows 11 uniquement.
- Le nombre est celui de la pastille de Discord (à laisser activée dans Discord › Notifications).
- `recent` contient les notifications encore présentes dans Windows, pas l'historique des conversations.
