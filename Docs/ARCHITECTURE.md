# Stardust Falls : architecture et feuille de route

Ce fichier est la référence du projet. À mettre à jour quand une décision change.

## 1. Principes

1. **Les données ne connaissent pas Unity.** Le monde (`VoxelWorld`), l'inventaire (`Inventory`) et la sérialisation sont du C# pur : testables, enregistrables, envoyables sur le réseau.
2. **Une seule porte pour modifier le monde** : `VoxelWorld.TryApply(EditRequest)`. Tout le reste (joueur, réseau, mods, outils) passe par elle.
3. **Une seule porte pour les touches** : `InputService`. Le code parle d'actions (`GameAction`), jamais de touches.
4. **Le contenu est identifié par des clés texte** (`stardust:dirt`, `monmod:marbre`). Les numéros internes sont attribués automatiquement au lancement, jamais saisis ni enregistrés. Un bloc et un objet peuvent porter la même clé (registres séparés).
5. **L'hôte décide, les clients demandent.** Chaque demande reçue est vérifiée (validité, portée, fréquence).
6. **Un composant qui manque un champ le dit** (`Debug.LogError` avec le nom du champ), il ne plante pas.
7. **Aucun champ statique modifiable** (règle Unity UAL0010). Pas de `Find` ni d'allocation dans `Update`.
8. **Un mod cassé est ignoré, jamais fatal.**

## 2. Organisation des scripts

```
Scripts/
  Content/     ContentKey, ModLoader            clés texte, chargement des mods
  Controls/    GameAction, InputService, KeyBindingsUI    toutes les touches
  Voxels/      Voxel, Chunk, VoxelWorld, ChunkMesher, ChunkView, VoxelWorldBehaviour,
               VoxelGraphics, IBlockRegistry    le terrain
               Liquid, LiquidSimulation, LiquidSimulator, WaterMesher    l'eau
  Blocks/      BlockData, BlockDatabase         définitions et registre des blocs
  Items/       ItemData, ItemDatabase, ItemStack, Inventory, InventoryCodec, IInventoryGateway,
               PlayerInventory, StorageContainer, InventoryUI    objets, inventaire, coffres
  Player/      PlayerController, ThirdPersonCamera, BlockInteractor, PauseMenu
  Saving/      WorldSerializer, SaveContainer, WorldStorage, SaveSystem
  Networking/  PlayerNetwork, WorldNetwork, PlayerInventoryNetwork, StorageNetwork,
               PlayerIdentity                   seul dossier qui connaît FishNet
  Editor/      BlockTextureImporter, ContentDataEditors,
               DatabaseWindow, DatabaseTab, BlocksTab, ItemsTab, DatabaseUtil    fenêtre Base de données
Shaders/       VoxelTerrain, VoxelWater, BlockPreview
Docs/          ARCHITECTURE.md, MODDING.md
```

Règle de dépendance : `Voxels`, `Items` (logique) et `Saving` ne dépendent ni de `Player` ni de `Networking`. Seuls `Player`, `Networking` et l'interface assemblent le tout.

## 3. Flux principaux

**Modifier un bloc** : touche → `InputService` → `BlockInteractor` → `WorldNetwork.Request` → (hôte) `VoxelWorld.TryApply` → `CellChanged` → `VoxelWorldBehaviour` marque les chunks → `ChunkMesher` (Burst) → `ChunkView`.

**Rejoindre une partie** : le client se connecte → l'hôte envoie la parcelle sérialisée et l'empreinte de ses blocs → le client refuse si l'empreinte diffère, sinon applique.

**Sauvegarde** : `SaveSystem` rassemble des sections (parcelle, coffres, joueurs) dans un `SaveContainer`, écrit par `WorldStorage` (écriture atomique, backups). La parcelle passe par `WorldSerializer` (palette de clés texte + cellules, gzip). Une nouvelle section s'ajoute sans toucher aux autres.

**Inventaire et coffres** : le joueur clique → `PlayerInventory.RequestClick` → `PlayerInventoryNetwork` envoie la demande à l'hôte → l'hôte applique la règle (`ApplyClick`) → il renvoie l'état complet. Poser ou casser un bloc retire ou donne l'objet côté hôte (`WorldNetwork`). Les coffres suivent le même principe (`StorageNetwork`).

**Fenêtre Base de données** (menu Stardust Falls) : une page par type de contenu (`ContentTab`). Pour une nouvelle page, hériter de `ContentTab` et l'ajouter dans `DatabaseWindow.OnEnable`.

**Eau** : `VoxelWorld.Voxel.liquid` = niveau de 0 à 8 couches (1/8 m, soit 3 pixels de 24 px/m), bit 7 = source. `Liquid` donne les règles (espace libre d'une cellule selon les dalles, faces ouvertes). `LiquidSimulation` ne calcule que les cellules actives (file d'attente, plafond par pas) ; seul l'hôte la lance (`LiquidSimulator`) et envoie les changements (`WorldNetwork`). `WaterMesher` fait un mesh d'eau transparent par chunk, sans collision. Le seau est un objet à état (`ItemStack.state` = couches contenues).

## 4. Décisions prises

| Sujet | Décision |
|---|---|
| Grille | Cubes de 1 m. Une cellule = un bloc entier ou deux moitiés (horizontales ou verticales) de blocs différents. |
| Chunks | 16 x 16 x 16 cellules. Parcelle de départ : 2 x 1 x 2 chunks (32 x 16 x 32 m). |
| Maillage | Burst, faces cachées retirées, occlusion et arêtes calculées au maillage, biseau dans le shader. |
| Réseau | FishNet, joueur-hôte, Tugboat puis Steam, plus tard code de partie (EOS). |
| Sauvegarde | Format versionné ; la palette de clés rend le fichier indépendant des numéros. |
| Interface | `OnGUI` provisoire. Remplacer par UI Toolkit en phase finale, la logique ne change pas. |
| Caméra | Troisième personne par défaut, première personne au choix (touche modifiable). Le choix est gardé. |
| Eau | Couches de 1/8 m ; surfaces comparées en absolu (une dalle compte comme une marche) ; pas de pression (l'eau ne remonte pas) ; sources pour lacs et océans ; l'hôte simule, les clients reçoivent. |
| Économie des dalles | Poser coûte 1 objet, casser en rend 1, qu'il s'agisse d'un bloc ou d'une dalle. |

## 5. Budgets de performance

- Image : 16,6 ms (60 i/s) en build.
- Reconstruction d'un chunk : moins de 2 ms. Surveiller `Voxels.BuildMesh` et `Voxels.Collider` dans le Profiler.
- Aucune allocation par frame dans le jeu normal (hors interface provisoire).
- Parcelle : prévoir jusqu'à 128 x 64 x 128 cellules avant de revoir le format (compression par séquences).

## 6. Feuille de route

**Phase A : fondations (faite)** : terrain, joueur, rendu, sauvegarde, réseau de base, inventaire, touches, mods de données.

**Phase B : multijoueur complet**
- Fait : inventaires et coffres synchronisés (l'hôte est maître) et enregistrés avec la parcelle ; pose et casse liées à l'inventaire.
- Reste : objets lâchés au sol ; position du joueur sauvegardée ; vérification des mods communs à la connexion (au-delà de l'empreinte des blocs) ; coffres posés par les joueurs (avec le système de meubles, phase D).

**Phase C : eau**
- Fait : simulation sur la parcelle (cellules actives, plafond par pas, hôte maître), rendu par couches, seau, nage.
- Reste : outil d'éditeur pour placer des sources (océan, lac), effet sous l'eau, sons, lac et cascade hors parcelle (décor : shader et particules, sans simulation).

**Phase D : construction et objets**
- Meubles et décors sur la grille (prefabs qui réservent des cellules).
- Outils, dureté des blocs, fabrication (dont tailler un bloc en deux dalles).
- Table de butin des blocs.

**Phase E : village**
- Outil d'éditeur pour construire le village avec les mêmes blocs, puis le figer en meshes statiques (non modifiable).
- NavMesh : village cuit une fois ; parcelle mise à jour par zones. PNJ, dialogues, emplois du temps.

**Phase F : ferme et auberge**
- Temps, saisons, météo. Cultures, animaux. Économie, auberge, clients.

**Phase G : finition**
- Steam (FishySteamworks, lobbies, invitations), code de partie.
- Menu principal, interface définitive, sons, localisation (textes en clés), accessibilité.
- Fichiers `asmdef`, tests automatiques, profilage en build.

## 7. Qualité et tests

- Les scripts de logique pure (`VoxelWorld`, `Inventory`, `WorldSerializer`, `ContentKey`) se testent sans scène. Prévoir un dossier `Tests/EditMode` quand le code sera découpé en assemblies (`asmdef`) : `Game.Core` (données), `Game.Runtime` (scène), `Game.Networking`, `Game.Editor`.
- À tester en priorité : sérialisation aller-retour, lecture d'un ancien fichier (version 1), `Inventory.Click`, refus des demandes invalides.
- Avant chaque jalon : une sauvegarde de test d'une ancienne version doit toujours se charger.

## 8. Risques connus

- Le client suppose qu'une modification sera acceptée (pas de retour de l'hôte) : un refus laisse un décalage visuel court. À corriger avec un retour explicite.
- Les positions des joueurs sont décidées par les clients : la vérification de portée de l'hôte limite les abus, mais ce n'est pas un anti-triche complet.
- Les mods de données ne peuvent pas ajouter de comportement. Le code (scripts) demandera un système d'extensions séparé et sécurisé.
