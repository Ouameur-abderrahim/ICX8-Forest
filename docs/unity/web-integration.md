# Intégration Unity ↔ page web

Une seule scène Unity sert les trois conditions. Le groupe est transmis au démarrage ; seul le
rendu de la lumière de signalisation du robot en dépend. Trajectoire, vitesses, zone de confiance,
sons, durées, carrefours, environnement et données enregistrées sont identiques.

## Vue d'ensemble

```mermaid
sequenceDiagram
    participant Page as experience.html (UnityBridge.js)
    participant JSLib as ForestExperiment.jslib
    participant Bridge as ExperimentBridge.cs
    participant Manager as ForestExperienceManager.cs
    participant Light as RobotLightController.cs

    Page->>Page: valide ?group=G1|G2|G3, installe window.ForestExperiment
    Page->>Bridge: createUnityInstance (chargement)
    Bridge->>JSLib: ForestExperiment_GetGroup()
    JSLib-->>Bridge: "G2"
    Bridge->>JSLib: onBridgeReady
    JSLib->>Page: window.ForestExperiment.onBridgeReady()
    Page->>Bridge: SendMessage("ExperienceManager", "SetExperimentalGroup", "G2")
    Manager-->>Bridge: OnExplorationStarted (arrivée en forêt)
    Bridge->>Page: onExperimentStarted → chronomètre
    loop chaque image
        Manager->>Light: Signal = Guiding | Waiting | Outside | Success
        Light->>Light: couleur selon ExperimentCondition.Current
    end
    Manager-->>Bridge: TrustZoneExited(n)
    Bridge->>Page: onTrustZoneExit("n")
    Manager-->>Bridge: OnExitReached
    Bridge->>Page: onExperimentCompleted({"exitFound":true,...})
```

## Fichiers

| Fichier | Rôle |
|---|---|
| `Assets/Scripts/Experience/ExperimentalGroup.cs` | `enum ExperimentalGroup { G1, G2, G3 }`, `enum RobotSignal`, `ExperimentCondition` (groupe courant, analyse de `?group=`). |
| `Assets/Scripts/Experience/ExperimentBridge.cs` | Reçoit les `SendMessage` de la page et appelle le JavaScript. Ajouté **à l'exécution** sur le GameObject qui porte `ForestExperienceManager` : la scène n'est pas modifiée. |
| `Assets/Plugins/WebGL/ForestExperiment.jslib` | `ForestExperiment_Call(name, arg)` et `ForestExperiment_GetGroup()`. Sans `window.ForestExperiment` (ex. `play.html`), ne fait rien. |
| `Assets/Scripts/Robot/TrustZoneTracker.cs` | Zone de confiance avec hystérésis, même algorithme que `web/site/src/features/experiment/TrustZoneTracker.js`. |
| `Assets/Scripts/Robot/RobotLightController.cs` | Rend le signal sémantique selon le groupe. |
| `Assets/Scripts/Experience/ForestExperienceManager.cs` | Calcule le signal, la zone de confiance, le ralentissement et la tombée de la nuit. |

## Groupe expérimental

Ordre de résolution (`ExperimentBridge.ResolveGroup`) :

1. `window.ForestExperiment.getExperimentalGroup()` (page `experience.html`) ;
2. paramètre `?group=` de l'adresse (`Application.absoluteURL`) ;
3. `ExperienceSettings.defaultGroup` (G3 par défaut : Éditeur, `play.html`).

La page envoie aussi `SetExperimentalGroup` dès que le pont est prêt (idempotent).

## Lumière par groupe

`ForestExperienceManager.CurrentSignal()` → `RobotLightController.Signal` :

| État de l'expérience | Signal | G1 | G2 | G3 |
|---|---|---|---|---|
| Approche, orbite, guidage, approche d'un carrefour | `Guiding` | éteinte | blanc continu | vert continu |
| Attention, attente du participant, attente au carrefour | `Waiting` | éteinte | blanc pulsé | orange pulsé |
| Participant hors zone de confiance, perdu, mauvaise direction | `Outside` | éteinte | blanc clignotant | rouge clignotant |
| Sortie atteinte | `Success` | éteinte | blanc continu | vert continu |

- **G1** : `attentionLight` désactivée et émission noire en permanence.
- Les motifs (continu, pulsé, clignotant) sont **identiques** en G2 et G3 : seule la couleur change.
- Couleurs réglables dans `ForestExperienceSettings.asset` : `signalWhite`, `signalGreen`, `signalOrange`, `signalRed`.
- La lampe torche du robot (éclairage du chemin la nuit) reste identique dans les trois groupes.

## Zone de confiance (10 m, hystérésis 10,5 m) et écart maximal de guidage (5 m)

| Distance robot ↔ participant | Comportement |
|---|---|
| ≤ 4 m | le robot avance à vitesse normale |
| 4 m < d ≤ 5 m (`followDistance`) | le robot ralentit (`slowSpeed`) |
| 5 m < d ≤ 10,5 m | le robot s'immobilise face au participant : il ne dépasse jamais 5 m d'avance et reste en vue |
| > 10,5 m (`stopDistance`) | hors zone de confiance : le robot attend (`WaitingForPlayer`) ; **une sortie est comptée** |
| retour ≤ 10 m (`resumeDistance`) | le compteur est réarmé ; le robot reprend dès que le participant revient à moins de 5 m |

Une sortie n'est comptée qu'au passage intérieur → extérieur, et seulement pendant la visite
guidée (après la rencontre avec le robot, avant la sortie). Rester dehors ou osciller autour
de 10,5 m ne compte qu'une sortie : il faut repasser sous 10 m pour réarmer le compteur.

## Chronologie

- Visite libre : **10 s** (`explorationDuration`), ou 10 s après la sortie du musée.
- `robotArrivesBeforeDusk = true` : le robot apparaît à la fin de la visite libre, pendant que
  la nuit tombe (`duskDuration` = 30 s). Placé à 18 m et marchant à 1,8 m/s, il rejoint le
  participant avant la nuit complète. `false` rétablit l'ancien enchaînement (crépuscule puis robot).

## API JavaScript appelée par Unity

`window.ForestExperiment` (défini par `UnityBridge.installJsApi()`) :

| Fonction | Argument | Moment |
|---|---|---|
| `getExperimentalGroup()` | — → `"G1"`… | au démarrage de la scène |
| `onBridgeReady()` | — | `ExperimentBridge.Start` |
| `onExperimentStarted()` | — | arrivée dans la forêt (`OnExplorationStarted`) : le chronomètre démarre seul, sans clic |
| `onTrustZoneExit(count)` | compteur cumulé (texte) | chaque sortie de zone |
| `onRobotStateChanged(state)` | nom `RobotMotionState` | changement d'état du robot |
| `onPlayerDistance(distance)` | mètres, `"2.40"` | 4 fois par seconde quand le robot est visible |
| `onExperimentCompleted(json)` | `{"exitFound":true,"group":"G2","trustZoneExitCount":3}` | sortie atteinte |

Le compteur transmis est **cumulé** : un même événement reçu deux fois ne compte qu'une fois côté page.

## Méthodes C# appelées par la page

`SendMessage("ExperienceManager", méthode, valeur)` :

| Méthode | Valeur | Effet |
|---|---|---|
| `SetExperimentalGroup` | `"G1"`, `"G2"`, `"G3"` | change le rendu de la lumière |
| `StartExperiment` | — | quitte la salle d'entrée (réservé ; la page ne l'envoie plus, le participant passe la porte) |
| `EndExperiment` | — | arrête les notifications vers la page |
| `UpdatePlayerDistance` | nombre | réservé à un capteur externe ; journalisé uniquement |
| `RegisterTrustZoneExit` | — | réservé à un capteur externe ; journalisé uniquement |

Les messages ne sont envoyés qu'après `onBridgeReady` : un build sans `ExperimentBridge`
ne reçoit aucun `SendMessage` (pas d'erreur « no receiver »), et la page passe en départ manuel.

## Recompiler

Unity fermé, puis :

```sh
npm run web:build   # compile la scène en WebGL, découpe et copie dans web-dist, vérifie
npm test
```
