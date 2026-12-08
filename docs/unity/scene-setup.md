# Scénario forêt — ICX8

## Scène et configuration livrée

Ouvrir `Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity`.
La racine **ForestExperience** contient le scénario. Les trois hyènes et leur groupe ont été retirés de cette scène ; leurs assets restent disponibles. Les deux méthodes automatiques de `HyenaTools` ne sont plus exécutées au chargement de l'éditeur.
Une sauvegarde de la scène avant intégration se trouve dans `Backups/Scenario/Scene_MAIN_before_scenario.unity` (hors Assets).

Unity 6000.3.25f1, URP 17.3.0, Input System 1.20.0 et AI Navigation 2.0.14 sont réutilisés. Aucun package supplémentaire n'est installé.

## Déroulement (session 4)

1. **Salle d'entrée (« monde réel »)** : après avoir mis le casque, l'utilisateur est dans une salle neutre et lumineuse (`ForestExperience/EntryRoom (monde réel)`), face à un panneau de bienvenue et à une porte lumineuse. Il entre dans la forêt en traversant la porte, ou automatiquement après `Lobby Auto Advance` (20 s, compte à rebours affiché).
2. **Fondu, puis arrivée devant le musée** : point `ForestArrival`, sur l'île du château au centre de la forêt, face au château. Les lumières du musée s'allument dès que l'utilisateur est dans `MuseumZone`.
3. **Exploration** : la nuit tombe au plus tard après `Exploration Duration` (30 s), ou `Museum Leave Delay` (10 s) après être sorti de la zone du musée. La transition dure 30 s.
4. **Robot** : il apparaît en priorité à environ 18 m devant l'utilisateur, dans la direction de son regard (`Robot Spawn Distance`), vient vers lui, attire son attention, fait son orbite, puis le guide sur environ 440 m. Si aucun point praticable n'est trouvé devant, il essaie progressivement les côtés, puis l'arrière en dernier recours. Le parcours retraverse le pont, passe à travers les arbres jusqu'au carrefour C09 (1er croisement), suit le sentier de la **forêt dense** du sud-est, puis atteint le 2e croisement et la sortie cachée entre deux arbres près de C10.
5. **Sortie** : robot vert, son de réussite, lumière rassurante. Puis fondu et **retour dans la salle d'entrée**, avec éclairage normal, forêt silencieuse et message « Vous êtes de retour dans le monde réel… vous pouvez retirer le casque ». C'est l'état `ExperienceCompleted`, déclenché une seule fois.

Nouveaux états (ajoutés en fin d'enum) : `Lobby`, `EnteringForest`, `ReturnToReality`. Nouveaux événements : `OnLobbyEntered`, `OnForestEntered`, `OnMuseumVisited`, `OnReturnedToReality`.
Sans salle assignée sur le manager (`Entry Room` vide), l'expérience démarre directement dans la forêt, comme avant.

### Construire / modifier

- `Tools > Forest Scenario > Setup Entry Room + Museum + Dense Route` enchaîne les trois outils suivants (idempotent) :
  - **Build Entry Room** : salle 8 × 10 × 3 m en (−1000, 0, −1000), matériaux dans `Assets/ForestExperience/Room/`, textes dans ExperienceSettings (`Room Welcome Text`, `Room Countdown Format`, `Room Return Text`).
  - **Place Museum Markers** : `ForestArrival` (point praticable le plus proche de la cour du musée, relié au pont) et `MuseumZone` (80 × 80 m autour du musée). Les deux peuvent être déplacés à la main.
  - **Rebuild Route** : parcours décrit par `@ForestArrival ~Château ~C09 C10+ !exit`. `~` = traversée NavMesh, nom seul = sentier, `+` = croisement forcé, `!exit` = sortie à 7 m au-delà. Les points sont posés sur la surface praticable la plus proche en hauteur du point précédent : jamais sur un toit ni sur le NavMesh caché sous le terrain. La sortie, sa lumière et les deux arbres d'encadrement sont déplacés. Pour un autre parcours, écrire une spécification dans `Logs/ForestScenarioRoute.request` pendant que l'éditeur est ouvert.
- Vérifier ensuite `Logs/ForestScenarioRouteReport.txt` : 0 inaccessible attendu.

## Démarrer sans casque

1. Ouvrir Scene MAIN et cliquer Play. On démarre dans la salle d'entrée.
2. Cliquer dans Game pour capturer la souris. WASD/ZQSD (selon la disposition physique du clavier) ou flèches pour marcher ; souris pour regarder ; Échap pour libérer la souris.
3. Marcher vers la porte lumineuse, ou attendre 20 s.
4. Explorer le musée. La nuit tombe au plus tard 30 s après l'arrivée. Suivre ensuite le robot jusqu'à la sortie ; le retour en salle est automatique.

## Inspector

Sélectionner `Assets/ForestExperience/ForestExperienceSettings.asset` : durées, distances, vitesses, accélération, rotation, sécurité, angle d'attention, délais, brouillard, couleurs, sons et courbes y sont regroupés. Les changements s'appliquent au prochain Play ; aucun état d'exécution n'est écrit dans cet asset.

Réglages initiaux : vitesse 1,8 m/s, vitesse lente 0,8 m/s, reprise à 3 m et arrêt au-delà de 5 m, approche à 2,5 m, délai de perte 4 s, répétition sonore espacée de 5 s, orbite de rayon 2 m. La durée de 6 s de l'orbite est une cible minimale ; obstacles et rotations peuvent la prolonger. Une orbite impossible ou interrompue par le déplacement du joueur s'arrête en sécurité. Le robot n'est jamais téléporté pour achever une orbite.

Pour un essai court : cocher **Debug Mode** et **Fast Exploration** (10 secondes). F8 ou le bouton du panneau fait avancer certaines étapes sans attendre. Le débogage ne déclenche pas la réussite depuis le début du scénario.

## Scripts et responsabilités

| Dossier | Script | Rôle |
|---|---|---|
| Experience | ForestExperienceManager | Machine à 14 états, progression, attente, perte et fin unique. |
| Experience | ExperienceState | Liste des états demandés. |
| Experience | ExperienceSettings | ScriptableObject de configuration partagé. |
| Experience | ExperienceEvents | Onze UnityEvents configurables dans l'Inspector, propres à la scène. |
| Experience | ExperienceCompletionMessage | Message de fin en world space (lisible dans le casque), créé à l'exécution ; texte, couleur, distance et police dans ExperienceSettings. |
| Environment | ForestEnvironmentDirector | Synchronise éclairage, audio et visibilité. |
| Environment | DayNightTransitionController | Soleil, ciel instancié, brouillard, ambiance et éclairage de sortie ; restauration à la destruction. |
| Environment | ForestAudioManager | Boucles vent/jour/nuit et courbes de volume ; AudioMixer optionnel. |
| Environment | ForestVisibilityController | Apparition graduelle des seules fougères décoratives dédiées ; atténuation optionnelle des marqueurs. |
| Robot | RobotGuideController | Présentation du modèle, orbite sûre et animation du guide. |
| Robot | RobotStateMachine | État comportemental observable et logs Debug. |
| Robot | RobotAttentionController | Coordination son, lumière et gestes ; acquittement par regard ou rapprochement. |
| Robot | RobotLightController | Pulsations douces, bleu/orange/vert et émission optionnelle. |
| Robot | RobotAudioController | Sons 3D, atténuation et limitation des répétitions. |
| Robot | RobotPathController | Trajets NavMesh complets, accélération, orientation, recalcul et détection de blocage. |
| Robot | RobotPlayerDetector | Distance horizontale, angle de regard et contrôle d'occlusion. |
| Navigation | GuideWaypoint | Type, rayon d'arrivée et cible directionnelle. |
| Navigation | GuidePath | Liste ordonnée et progression du parcours. |
| Navigation | CrossroadTrigger | Déclenche le ralentissement du guide avant la bifurcation correspondante. |
| Navigation | ExitTrigger | Détection de la position au sol dans le volume, y compris sans Rigidbody sur le casque. |
| XR | XRPlayerReference | Référence centralisée caméra/origine, détection facultative de XROrigin et projection au sol. |
| XR | PlayerMovementTracker | Vitesse filtrée, durée immobile et rejet des sauts de téléportation. |
| XR | ForestDesktopPlayer | Contrôleur FPS de test avec le nouveau Input System. |
| Debug | ExperienceDebugPanel | État, distance, waypoint, temps, vitesse et bouton Debug. |
| Debug | ExperienceGizmos | Tracé des waypoints et distances dans Scene View. |
| Editor | ForestScenarioTools | Configuration explicite de la scène et validation des références/segments. |
| Editor | ForestScenarioPlayTest | Test Play Mode avec joueur simulé ; clones des réglages, aucune durée de test sauvegardée. |

Les changements de scénario sont décidés uniquement par ForestExperienceManager. RobotStateMachine expose l'état du robot ; il ne déclenche pas une seconde progression concurrente.

## Robot

Le RoboSphère déjà présent est réutilisé dans `ForestExperience/RobotGuide — RoboSphere` : Animator, matériaux URP, Eye Light, Flashlight et AudioSource. Le NavMeshAgent est un composant de cette racine, pas un objet enfant. Le modèle est sous GesturePivot pour permettre un geste sans déplacer la racine de navigation.

Pour remplacer le modèle : conserver la racine et ses composants, assigner Model Root, Animator et Gesture Pivot, ainsi que Visual Target sur le détecteur. Désactiver tout script de démonstration `RobotFreeAnim` (ancien Input Manager) et le root motion. Réassigner les paramètres d'animation si le nouvel Animator n'utilise pas Open_Anim et Walk_Anim.

Ne pas activer simultanément ForestGuideRobot et RobotGuideController : ils se disputeraient le mouvement et l'environnement.

## NavMesh

`ForestExperience/Forest NavMesh` contient une NavMeshSurface. La cuisson livrée utilise les colliders des terrains et obstacles, exclut le layer Ignore Raycast du joueur et emploie un type d'agent de rayon 0,35 m, hauteur 1 m, pente maximale 45° et marche 0,35 m. Les données sont enregistrées dans `Assets/ForestExperience/ForestNavMesh.asset`.

Après modification des obstacles : sélectionner la surface, vérifier les colliders des troncs, rochers et constructions, puis Bake dans l'Inspector. Le type d'agent de la surface doit correspondre à celui de RoboSphère. Les nouvelles zones de feuillage sont décoratives : ne pas leur ajouter de colliders qui apparaissent à la nuit.

Lancer `Tools > Forest Scenario > Validate Configuration` pour vérifier les segments. Un trajet partiel ou impossible est refusé par le robot ; aucun déplacement direct de Transform ne remplace une navigation en échec. Une grande forêt peut demander un temps de cuisson sensible.

## Waypoints, croisements et sortie

GuidePath conserve le tracé sinueux du réseau existant Départ → J1 → J2 → J3 → J4 → J5 → J6, puis une sortie forestière. Les waypoints rapprochés servent à respecter les chemins, pas à créer des arrêts systématiques.

Pour modifier le parcours : déplacer les GameObjects WP, régler Type (Normal, SlowDown, Crossroad, AttentionPoint, Exit) et conserver l'ordre du tableau Waypoints. Le dernier doit être Exit. Revalider les trajets après chaque modification.

Un waypoint Crossroad doit se situer **avant** la bifurcation. Son Direction Target désigne le bon chemin au-delà du croisement. Le BoxCollider de CrossroadTrigger doit être en Trigger et référencer ce waypoint et le manager. Le ralentissement dispose aussi d'un seuil de distance, pour ne pas dépendre uniquement des callbacks physiques. Le robot attend à moins de 3 m du joueur et s'oriente avant de repartir.

ExitArea utilise un BoxCollider en Trigger. Le waypoint Exit et le volume doivent se recouvrir. Seul le joueur atteignant cette zone pendant la dernière portion peut terminer l'expérience ; la présence du robot ne suffit pas. Repositionner aussi les deux arbres d'encadrement et la lumière si la sortie est déplacée.

## Sons, lumières et visibilité

- Wind Clip : Breeze Long existant ; Night Clip : Cricket Long existant.
- Attention Clip et Success Clip : deux signaux synthétiques courts créés dans `Assets/ForestExperience/Audio`.
- **Day Clip est volontairement vide** : aucun chant d'oiseaux diurnes identifié dans les assets existants. Ajouter un clip d'oiseaux en boucle pour compléter cette couche. Les sons de grillons restent disponibles ; aucun clip de cigales dédié n'a été identifié.
- Aucun AudioMixer existant détecté. Pour en utiliser un : assigner Mixer, router Day et Night dans deux groupes et exposer les paramètres ForestDay/ForestNight. Sans groupe/paramètre compatible, les volumes des AudioSources servent de repli.
- Les sources d'ambiance sont 2D ; le signal du robot est 3D. Il ne doit y avoir qu'un AudioListener actif.
- La Directional Light existante est reliée à DayNightController. La skybox est instanciée à l'exécution pour préserver le matériau original. L'éclairage du musée reste indépendant.
- La densification concerne les fougères supplémentaires. Les terrains et leur peinture de chemins ne sont pas modifiés pendant l'expérience. La visibilité des chemins diminue par l'obscurité et le brouillard ; les anciens panneaux d'expérimentation sont désactivés dans cette scène.

## XR

XR Interaction Toolkit, XR Plugin Management et OpenXR ne sont pas installés dans ICX8. L'expérience fournie est donc exécutable au clavier/souris et préparée pour l'intégration XR, sans prétendre être déjà testée sur casque.

Après installation et configuration des packages officiels pour le casque cible :

1. Ajouter un XR Origin avec sa caméra et la locomotion XRI adaptée.
2. Désactiver le GameObject DesktopPlayer, y compris sa caméra et son AudioListener.
3. Assigner Origin et Head Camera dans XRPlayerReference ; le XROrigin actif est également détecté automatiquement.
4. Vérifier Ground Mask et Sight Mask : exclure les colliders du rig XR pour que la projection au sol ne touche pas son propre corps.
5. Tester déplacements physiques, locomotion, téléportation, occlusion du regard et sortie.

Le scénario ne déplace ni ne tourne la tête du joueur XR. La détection d’écart tient compte des détours du NavMesh autour des obstacles, pour éviter les faux rappels.

Le critère de regard utilise la direction du casque ; aucun suivi oculaire n'est requis. Le message final OnGUI est réservé au desktop ; connecter OnExperienceCompleted à un Canvas World Space pour un message dans le casque.

## Corrections de la session 2 (validation Play Mode)

Le premier test automatisé échouait : le robot restait bloqué en `PlayerLost` au premier croisement (WP_06). Corrections apportées :

| Problème constaté | Correction |
|---|---|
| Le NavMesh impose des détours (WP_05→06, après chaque croisement) ; le joueur qui suit le robot était jugé « hors parcours » et jamais récupéré. | Le corridor de parcours inclut le chemin NavMesh courant du robot et le segment robot→waypoint. « Mauvaise direction » exige d'être loin du robot **et** du parcours. Retour à moins de `resumeDistance` du robot = récupération. |
| Orbite bloquée ou très lente (22–24 s). | `Go()` replanifie immédiatement quand la cible change ; avance tout en tournant sous `turnInPlaceAngle` ; segments d'au moins `orbitMinLeg` ; `orbitAcceleration` pendant l'orbite ; `orbitPointTimeout` pour sauter un point inaccessible. Orbite mesurée : 6 s. |
| Freinage complet à chacun des 75 waypoints. | Freinage uniquement aux points d'arrêt (Crossroad, AttentionPoint, Exit). |
| Robot figé dès que l'utilisateur est à moins de 1,55 m, même derrière lui. | Arrêt de sécurité seulement si le prochain déplacement entre dans `personalSpace`. Si l'utilisateur barre le passage : le robot le regarde, l'invite (son/lumière/geste), puis fait un pas de côté après `blockedBypassDelay`. |
| Signal unique, jamais répété, en attente / perte / croisement. | Répétition espacée de `attentionRepeatDelay`. |
| Vent constant. | Le vent monte vers `windNightVolume` avec la courbe nocturne. |
| Pas de message de fin dans le casque. | `ExperienceCompletionMessage` (désactivable : `showCompletionMessage`). |

Nouveaux réglages (ExperienceSettings) : `orbitPointTimeout`, `orbitLookahead`, `orbitMinLeg`, `orbitAcceleration`, `turnInPlaceAngle`, `personalSpace`, `blockedBypassDelay`, `bypassStep`, `bypassTimeout`, `windNightVolume`, bloc *Completion message*.

### Pentes du sentier (traitées en session 3)

Le rapport de détours (`Tools > Forest Scenario > Route Detour Report`, résultat dans `Logs/ForestScenarioRouteReport.txt`) montrait, avec une pente d'agent de 45°, 5 segments où le robot faisait un long détour : jusqu'à 112 m pour 4 m de sentier après WP_20. En cause, une marche de terrain de 62 à 65° juste après trois croisements.

Traitement :
1. `Tools > Forest Scenario > Smooth Trail Ledges` : rampe linéaire étroite (demi-largeur 1,2 m, bords adoucis sur 1 m) sur WP_19→22 (32°), WP_35→38 (29°) et WP_48→51 (25°). Terrains modifiés : `DEMO_Terrain_01_StreamTerrain` et `DEMO_Terrain_04`, Undo possible.
2. Pente max de l'agent du robot : 50° (`ForestScenarioTools.RobotMaxSlope`), puis `Tools > Forest Scenario > Rebake NavMesh (robot slope)`. La recuisson réécrit le même asset `ForestNavMesh.asset` (GUID conservé) en 3 s environ.
3. `Tools > Forest Scenario > Snap Route To NavMesh` : recale verticalement waypoints et triggers de croisement (24 objets), puis sauvegarde la scène.

Résultat : 0 détour et 0 segment inaccessible sur les 76 segments.

Après toute modification du terrain ou des obstacles, enchaîner : Rebake → Snap Route → Route Detour Report. Ces commandes peuvent aussi être lancées en créant `Logs/ForestScenarioRebake.request` (contenu facultatif : pente en degrés), `Logs/ForestScenarioSnapRoute.request` ou `Logs/ForestScenarioRouteReport.request` pendant que l'éditeur est ouvert.

### Orbite

L'orbite enchaîne ses segments dans la même image (aucune image d'arrêt entre deux segments) et saute immédiatement un point inaccessible. Durée mesurée : 6,1 s à cadence normale. Le test plafonne `Time.maximumDeltaTime` pour rester reproductible même quand l'éditeur, en arrière-plan, tourne à quelques images par seconde.

## Contrôles et restauration

`Tools > Forest Scenario > Configure Main Scenario` est idempotent : si le manager existe, la commande valide au lieu de reconstruire la scène.
`Tools > Forest Scenario > Run Play Mode Validation` exécute un joueur simulé accéléré (il suit le chemin NavMesh du robot, s'arrête, part dans une mauvaise direction, revient, s'écarte si le robot doit passer), vérifie attente, séparation/récupération, croisements et fin unique. Sans ouvrir le menu : créer le fichier `Logs/ForestScenarioPlayTest.request` pendant que l'éditeur est ouvert. Résultat dans `Logs/ForestScenarioPlayTest.txt`. Les contrôles des références et du NavMesh sont dans `Logs/ForestScenarioValidation.txt`.

La sauvegarde hors Assets permet de récupérer l'état précédant cette intégration. Les assets de terrain partagés n'ont pas été intentionnellement modifiés par l'outil du scénario ; les changements locaux déjà présents avant cette tâche ont été conservés.

Ne pas utiliser les anciens menus de reconstruction du château ou de placement d'animaux pour configurer ce scénario : ils servent à l'ancien mode de démonstration.

## Session 5 — Forêt complète (densification)

`Tools > Forest Scenario > Densify Forest (fill empty areas with trees)` (ou `Logs/ForestScenarioDensify.request`)
plante des arbres de terrain (pin 62 %, mélèze 23 %, cèdre 15 %, taille et teinte variées) dans les zones vides de tous les terrains :
- espacement ≈ 6 m (écart minimal 4,3 m) partout, ≈ 3,6 m (écart 2,9 m) dans le **cœur dense** (75 m autour de C09, C10, C14 et de la sortie) ;
- zones laissées dégagées : lac et ruisseau (+4 m), île du château / `MuseumZone` (+12 m), sentiers (4 m) et carrefours (7 m),
  couloir du parcours guidé (5 m de chaque côté), croisements (8 m), sortie (6 m), `ForestArrival` (26 m : orbite + apparition du robot),
  pentes > 34°, rochers et bâtiments ;
- aucun arbre existant n'est supprimé ; annulable par Undo ou en restaurant les `TerrainData` depuis git.

Résultat : +10 774 arbres (dont 1 448 dans le cœur dense). Après plantation : **Rebake NavMesh** (50°), rapport de parcours
0 détour / 0 inaccessible, test Play Mode PASS.
Attention : si le parcours est reconstruit plus tard (`Rebuild Route`), le nouveau tracé peut traverser des arbres plantés ici.
Rebaker puis lire le rapport de détours ; supprimer à la main (outil pinceau du terrain, Shift) les arbres qui bloquent.

## Session 6 — Tablette (manette à l'écran) et guidage sur les sentiers

### Jouer sur tablette
`TouchGamepad` (créé automatiquement par `ForestDesktopPlayer`, aucune configuration de scène) :
- **joystick « Avancer »** à gauche : il apparaît sous le pouce ;
- **joystick « Caméra »** en bas à droite (même aspect que « Avancer ») : la vue tourne en continu à `gamepadLookSpeed` °/s ;
- **glisser sur la moitié droite** pour regarder aussi ;
- boutons **Courir** (à maintenir) et **Recentrer** (vue horizontale), à gauche du joystick caméra ;
- plusieurs doigts en même temps ; manette masquée quand un casque XR est actif.

Une manette physique marche aussi : stick gauche pour avancer, stick droit pour regarder, clic du stick gauche ou gâchette droite pour courir, Y pour recentrer. Au clavier, Maj fait courir.

Réglages (`ExperienceSettings > Tablet touch controls / gamepad`) :
- `Touch Controls` : Auto = tablette ou téléphone uniquement ; Always = aussi sur PC, la souris joue le doigt ; Never ;
- `touchLookSensitivity`, `gamepadLookSpeed`, `runMultiplier`, `touchControlsScale`, `touchControlsOpacity`.

Le test Play Mode vérifie la manette : stick, relâchement, regard, course.
Pour une tablette, passer la plateforme de build sur Android ou iOS (File > Build Profiles).

### Guidage logique sur les sentiers
Parcours : `@ForestArrival ~Château Impasse_A !exit`.
- Musée → pont → pied du pont (`Château`), puis **uniquement les sentiers** :
  J6 → J5 → J4 → J3 → J2 → J1 → cul-de-sac « Impasse A » ;
- la sortie est cachée 7 m après le bout du sentier, entre les arbres ;
- longueur 417 m, 6 croisements : le robot s'arrête et montre la direction à **chaque** vrai embranchement (nœud de degré ≥ 3) ;
- pourquoi pas la forêt du sud-est : le réseau de sentiers du château n'y est relié que par un détour de 2,3 km ;
- dans une spec, un espace dans un nom de nœud s'écrit `_`.
Après la reconstruction : `Densify Forest` a rebouché l'ancien couloir à travers bois et densifié la forêt autour de la nouvelle sortie (+3 879 arbres).
Résultat : rebake à 50°, 0 détour / 0 inaccessible, test PASS.

### Départ en forêt (plus devant le musée)
Parcours : `C91 Impasse_A !exit`.
- Départ au carrefour **C91**, en forêt au sud, à environ 450 m du musée. `ForestArrival` y est déplacé automatiquement, face au sentier.
- Le robot suit les sentiers C91 → C92 → K2 → J4 → J3 → J2 → J1 → Impasse A : 357 m, 6 croisements, 1 petit détour de 7 m avant un croisement.
- Le musée n'est plus sur le trajet : la nuit tombe après `explorationDuration` (30 s). Le test n'exige la visite du musée que si `ForestArrival` est dans `MuseumZone`.
- Pour revenir au départ devant le musée : `Tools > Forest Scenario > Rebuild Route` avec la spec `@ForestArrival ~Château Impasse_A !exit`, après avoir replacé `ForestArrival` devant le musée.
- Correctif : le robot vise 85 % d'`approachDistance`. S'arrêter pile à 2,50 m le laissait bloqué jusqu'au délai maximal (3 min).

### Robot silencieux
`ExperienceSettings > Audio > Robot Sounds` (décoché par défaut) : plus de signal d'attention ni de carillon de réussite.
Toutes les sources audio du robot sont coupées. Le guidage passe par la lumière, les gestes et l'orientation du robot.
Les sons de la forêt (vent, jour, nuit) ne changent pas. Cocher la case pour réactiver les sons du robot.

### Destination = musée, sortie visible, eau masquée, sons d'animaux, saut
- **Parcours** `C91 Château ~@Museum !exithere` : forêt C91, sentiers C92, K2, J6, puis le pied du pont, le pont, et l'**entrée du musée**.
  L'entrée du musée est la sortie, d'où l'on retourne à la salle d'entrée. 457 m, 3 croisements.
  Tokens : `~@Objet` = trajet sur le NavMesh jusqu'à un objet de la scène (`~@Museum` = entrée du musée, marqueur `Museum entrance`) ;
  `!exithere` = sortie sur le dernier point.
- **Sortie visible** : arche verte lumineuse avec **SORTIE** (lisible des deux côtés), sous-titre « Retour au monde réel » et lumière verte.
  L'arche est enfant d'`ExitArea` : elle suit la sortie et est reconstruite à chaque `Rebuild Route`.
  Menu `Tools > Forest Scenario > Build Visible Exit`. Textes : `exitSignText`, `exitSignSubtitle`.
- **Couches d'eau** (ruisseau sur l'ancien sentier, lac du château) **masquées**, pour voir la texture réelle du sol.
  `Tools > Forest Scenario > Water Layers > Show / Hide`. Rien n'est supprimé.
- **Sons** : plus de bruit de vent (`windAmbience` décoché). Il reste la boucle de grillons la nuit et des **cris d'animaux** aléatoires,
  spatialisés à 8–25 m de l'utilisateur toutes les 5–12 s : grenouilles et grillons le jour, chouette, loups, chauves-souris et grenouilles la nuit.
  Réglages : `animalDayClips`, `animalNightClips`, `animalVolume`, `animalInterval`, `animalDistance`.
- **Saut** : ✕ sur PS4 (A sur Xbox), Espace, bouton tactile « Sauter ». `jumpHeight` vaut 1 m ; 0 désactive le saut.
- **Début de la visite par la porte** : `lobbyPortalOnly` (coché) = la visite ne démarre **qu'en traversant la porte lumineuse** de la salle, sans minuterie.
  Le panneau affiche `roomPortalHint`. À l'arrivée en forêt, le message `visitStartMessage` (« La visite commence ») s'affiche
  devant l'utilisateur pendant `visitStartMessageDuration` s (texte en 3D, lisible aussi dans un casque).
  Décocher pour revenir à l'entrée automatique au bout de `lobbyAutoAdvance` s. Les boutons tactiles sont masqués (`touchControls` = Never).

### Obstacles, alarme de mauvaise direction, pas du visiteur
- **Arbres = obstacles pour le robot** : `NavMeshSurface` ne prend pas en compte les arbres du terrain. Pendant chaque `Rebake`, un volume
  « Not Walkable » temporaire est donc placé autour de chaque tronc (pin, mélèze, cèdre, souche : 20 219), puis supprimé après le calcul.
  `Tools > Forest Scenario > Report Robot Obstacles` vérifie l'effet (49/49 troncs exclus du NavMesh). Le parcours reste sans zone inaccessible.
- **Alarme de mauvaise direction** (`wrongWayAlarm`) : si le visiteur s'éloigne à la fois du robot et du parcours pendant plus de
  `wrongWayAlarmDelay` (1,5 s), la lumière du robot **clignote en rouge** (`wrongWayColor`, `sirenFlashRate`) et une **sirène deux tons**
  (« pin-pon » 435/651 Hz, générée, ou `sirenClip`) retentit depuis le robot. Tout s'arrête dès que le visiteur revient.
  La sirène est indépendante de `robotSounds` : c'est un signal de sécurité.
- **Pas du visiteur** : un son de pas sur l'herbe tous les `footstepStride` m (0,75 m), avec hauteur et volume légèrement variés.
  Silencieux dans la salle, pendant les fondus et pendant les sauts. Réglages : `footstepClips`, `footstepVolume`.

### Sortie près du rond-point du puits (au pied du rempart)
- Le rond-point pavé avec le puits (`castle/well`, vers 268, 308, 252) est sur une place **fermée par le rempart** :
  un mur de 9 m tout autour, sans passage à pied. Il n'est accessible ni au robot ni au visiteur.
- La sortie est donc **au pied du rempart, au bout de l'allée pavée est** du rond-point, au marqueur `Exit roundabout` (296,5 ; 303 ; 281,5).
  L'arche SORTIE y est reconstruite automatiquement.
- Parcours `C91 Château ~@Exit_roundabout !exithere` : 570 m, 3 croisements, 0 zone inaccessible.
- Pour déplacer la sortie : bouger `Exit roundabout`, puis `Rebuild Route` avec cette spec.
  Requête `Logs/ForestScenarioExitNear.request` : « at x z » pour un point précis, « well » pour le point accessible le plus proche d'un objet.
- Sons du robot : tous coupés (`robotSounds` et `wrongWaySiren` décochés). L'alarme de mauvaise direction n'affiche plus que la lumière rouge.
  Elle se déclenche quand le visiteur **marche** hors du parcours pendant plus de 1,5 s, ou quand le robot l'a perdu alors qu'il est hors du parcours.

### Sortie devant tower5, à côté de la porte principale (26 novembre 2026)
- La sortie est déplacée devant `Castle - island/castle/tower5`, sur le côté de l'entrée principale, au point **(206,73 ; 301,08 ; 186,18)**. L'arche SORTIE, sa lumière et le déclencheur de fin de visite suivent le waypoint final.
- Le marqueur conserve son nom historique `Exit roundabout`, mais se trouve désormais devant tower5. La spécification reste `C91 Château ~@Exit_roundabout !exithere`.
- Parcours reconstruit : environ **406 m**, **168 waypoints**, **3 croisements**. Vérification NavMesh : **0 segment inaccessible**.

### Raccordement après déplacement manuel de la porte
- La porte déplacée et redimensionnée est conservée : seuil **(208,365 ; 302,747 ; 198,664)**. Le robot termine à **0,75 m devant**, au point **(207,897 ; 302,875 ; 198,079)** ; le volume de fin de visite est aligné sur la porte.
- Seule l'approche finale est prolongée : **175 waypoints**, **0 segment inaccessible** après vérification NavMesh.
- Pour un prochain déplacement de `Exit marker`, utiliser **Tools > Forest Scenario > Update Route To Moved Exit**. Cet outil conserve la géométrie de l'arche et le parcours existant, puis raccorde sa dernière portion à un point accessible devant la porte. Il refuse les points sous le château ou sur son toit.
- Automatisation équivalente : créer `Logs/ForestScenarioSyncExit.request` en mode édition. Résultat dans `Logs/ForestScenarioSyncExit.txt`, contrôle des segments dans `Logs/ForestScenarioRouteReport.txt`.
