# Scénario forêt — ICX8

## Scène et configuration livrée

Ouvrir `Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity`.
La racine **ForestExperience** contient le scénario. Les trois hyènes et leur groupe ont été retirés de cette scène ; leurs assets restent disponibles. Les deux méthodes automatiques de `HyenaTools` ne sont plus exécutées au chargement de l'éditeur.
Une sauvegarde de la scène avant intégration se trouve dans `Backups/Scenario/Scene_MAIN_before_scenario.unity` (hors Assets).

Unity 6000.3.25f1, URP 17.3.0, Input System 1.20.0 et AI Navigation 2.0.14 sont réutilisés. Aucun package supplémentaire n'est installé.

## Démarrer sans casque

1. Ouvrir Scene MAIN et cliquer Play.
2. Cliquer dans Game pour capturer la souris. WASD/ZQSD selon la disposition physique du clavier ou flèches pour marcher ; souris pour regarder ; Échap pour libérer la souris.
3. Explorer pendant 120 secondes. La transition crépusculaire dure 40 secondes.
4. Regarder RoboSphère lorsqu'il se présente, puis le suivre. Il attend quand on s'arrête et aux croisements ; il rappelle le joueur qui s'écarte.
5. Entrer dans ExitArea entre les deux arbres de sortie. La réussite est déclenchée une fois par session Play ; relancer Play crée une nouvelle expérience.

Le joueur FPS est distinct du guide. Les anciens `ForestGameSetup`, `ForestGuideRobot` et `ForestPathNetwork` sont conservés mais désactivés dans cette scène. Leurs anciens comportements restent dans les scripts. Le bootstrap historique voit toujours ForestGameSetup et ne crée donc pas de joueur supplémentaire.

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
