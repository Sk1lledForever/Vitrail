# Create a widget

A widget is a folder containing a `widget.json` file, in `%APPDATA%\Vitrail\widgets\`.
Gallery › **My creations** opens that folder and adds an example if it is empty. Vitrail reads the file again each time you save it;
if there is a mistake, the widget shows the line to fix.

```json
{
  "name": "Bitcoin",
  "description": "Price in euros",
  "sizes": ["S"],
  "options": [{ "key": "coin", "label": "Coin", "type": "choice", "default": "BTC", "choices": ["BTC", "ETH"] }],
  "sources": { "api": { "type": "http", "url": "https://api.coinbase.com/v2/prices/{option.coin}-EUR/spot", "every": 120 } },
  "sample": { "api": { "data": { "amount": "60000" } } },
  "layout": { "type": "column", "children": [
    { "type": "text", "text": "{option.coin}", "weight": "bold", "color": "AccentText" },
    { "type": "text", "text": "€{api.data.amount|#,0}", "size": 26 }
  ] }
}
```

## File
`name` (required), `description`, `glyph` (Segoe Fluent Icons code), `category`, `sizes` (`S`, `M`, `L`), `options`, `sources`,
`sample` (preview data), `layout`, and `layouts` for content specific to one size (`{ "S": …, "L": … }`).
Option types: `text`, `choice`, `bool`, `folder`, `date`.

## Sources
| `type` | Available fields | Settings |
|---|---|---|
| `http` | The JSON returned by the site | `url`, `every` (300 s, at least 30) |
| `file` | The file's JSON, or `text` for other files | full `path`, `every` (10 s) |
| `time` | `now` | `every` |
| `system` | `cpu`, `memory`, `disk`, `battery` (0 to 1), `memoryUsed`, `memoryTotal`, `diskFree` (GB), `plugged` | `every` |
| `discord` | `running`, `known`, `unread`, `dot`, `access`, `recent` (`from`, `text`, `at`) | `every` (4 s) |

Limits: 2 MB per read. In `url`, only options are filled in. A click can only open `https`, `http` or `discord` links.

## Data in text
`{source.field.0.name}`, with an optional .NET format: `{api.price|0.00}`, `{time.now|HH:mm}`, `{pc.cpu|0%}`, `{x.name|upper}`.

## Blocks
| `type` | Fields |
|---|---|
| `text` | `text`, `size`, `weight` (`light`, `medium`, `semibold`, `bold`), `wrap` |
| `icon` | `glyph`, `size` |
| `image` | `url`, `size`, `radius` |
| `ring`, `bar`, `spark` | `value`, `max` (1 by default), `size`; `ring` accepts `children` in its centre |
| `button` | `glyph`, `text` (tooltip), `click` |
| `list` | `items`, `limit`, `gap`, `template` (data in `item`) |
| `row`, `column` | `children`, `gap` |
| `grid` | `children`, `columns` |
| `spacer` | `size`, or `grow` |

For all: `if` (`a.b`, `!a.b`, `a.b > 0`), `margin`, `align`, `valign` (`start`, `center`, `end`, `stretch`), `grow` (share of the remaining space),
`click` (`{ "open": "https://…" }` or `{ "refresh": true }`). `color`: `Fg`, `Fg2`, `Fg3`, `Accent`, `AccentText` or `#RRGGBB`.

## Discord
No token or password: Vitrail reads Discord's taskbar badge and its Windows notifications, on this PC.
- The Discord window must be open or minimised, not just in the notification area. Windows 11 only.
- The number is the one on Discord's badge (keep it enabled in Discord › Notifications).
- `recent` holds the notifications still present in Windows, not the conversation history.
