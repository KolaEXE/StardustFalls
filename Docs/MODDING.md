# Créer un mod (blocs et objets)

Un mod est un dossier dans `Mods/` (à côté des sauvegardes, dans le dossier de données du jeu : le chemin est affiché au lancement). Le jeu le charge au démarrage. Un mod invalide est ignoré avec un avertissement dans la console.

## Structure

```
Mods/
  monmod/
    mod.json
    blocks/marbre.json
    items/marbre.json
    textures/marbre_dessus.png
    textures/marbre_cote.png
```

## mod.json

```json
{ "id": "monmod", "name": "Mon mod", "version": "1.0.0" }
```

`id` : minuscules, chiffres, `_` et `-`. Toutes les clés du mod commencent par `monmod:`. L'identifiant `stardust` est réservé au jeu.

## Un bloc : blocks/marbre.json

```json
{
  "key": "monmod:marbre",
  "color": "#d8d8e0",
  "top": "textures/marbre_dessus.png",
  "side": "textures/marbre_cote.png",
  "bottom": "textures/marbre_dessus.png"
}
```

- Les images font **24 pixels de large**, 24 de haut (ou 12 : l'image est alors répétée).
- `color` sert si une image manque.
- Les trois images sont facultatives.

## Un objet : items/marbre.json

```json
{
  "key": "monmod:marbre",
  "name": "Marbre",
  "maxStack": 64,
  "block": "monmod:marbre",
  "icon": "textures/marbre_cote.png"
}
```

- `block` : la clé du bloc que l'objet pose (vide pour un objet qui ne se pose pas).
- Sans `icon`, l'objet utilise le dessus de son bloc.

## Règles

- Un mod ne peut définir que des clés de son propre espace.
- Les chemins d'images restent dans le dossier du mod. Chaque fichier fait moins de 512 Ko.
- Pour jouer à plusieurs, tout le monde doit avoir les mêmes mods ; sinon la connexion est refusée.
- Retirer un mod d'une partie enregistrée : ses blocs deviennent de l'air au chargement (un avertissement le dit, et un backup automatique est créé avant).
- Les mods ne contiennent pas de code pour l'instant.
