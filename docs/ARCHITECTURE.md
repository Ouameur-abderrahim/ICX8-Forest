# Architecture du projet

Le projet conserve la structure attendue par Unity à la racine. L’interface web est organisée par fonctionnalité, avec une séparation entre les règles de l’étude, leur affichage et les accès techniques.

## Interface web

| Dossier dans `web/site/src` | Responsabilité | Exemples |
| --- | --- | --- |
| `pages/` | Initialiser une page, relier les événements aux modules et piloter le parcours | `home.js`, `questionnaire.js`, `experience.js`, `dashboard.js` |
| `features/conditions/` | Présenter et choisir G1, G2 ou G3 | `GroupSelector.js`, `GroupCard.js` |
| `features/experiment/` | Mesurer une visite et gérer son cycle de vie | `ExperimentSession.js`, `GameTimer.js`, `TrustZoneTracker.js` |
| `features/questionnaire/` | Définir les questions, valider les réponses et préparer les enregistrements | `questions.js`, `validation.js`, `SurveyFlow.js`, `SurveyFields.js` |
| `features/results/` | Lire et enregistrer les résultats, sélectionner les lignes, calculer, exporter et afficher | `ResultsManager.js`, `selectors.js`, `statistics.js`, `exportResults.js`, `DashboardView.js` |
| `integrations/unity/` | Charger le moteur et traduire les messages Unity en événements JavaScript | `UnityBridge.js` |
| `shared/core/` | Navigation, événements et machine à états | `Router.js`, `EventBus.js`, `StateMachine.js` |
| `shared/storage/` | Accéder au stockage JSON du navigateur | `StorageService.js` |
| `shared/ui/` | Composants visuels communs | Bouton, fenêtre modale, toast, badge |
| `shared/utils/` | Fonctions techniques communes | DOM, dates, validation, téléchargement |
| `config/` | Paramètres et constantes du protocole et du moteur | Groupes, rayons, version, chemins Unity |

Les pages sont des points d’entrée, jamais des dépendances d’un autre module. Les composants partagés ne dépendent pas des fonctionnalités. Les fonctionnalités peuvent utiliser des fonctions pures d’une autre fonctionnalité : par exemple, les statistiques lisent les définitions du questionnaire.

Les fichiers `questions.js`, `validation.js`, `statistics.js` et `selectors.js` n’accèdent ni au DOM ni au stockage. `DashboardView.js` construit l’affichage ; `pages/dashboard.js` lit le stockage, applique les filtres et branche les événements. L’export CSV/JSON est séparé du téléchargement navigateur.

```mermaid
flowchart TD
  Pages[Pages HTML et modules pages] --> Features[Modules fonctionnels]
  Pages --> Bridge[Adaptateur Unity]
  Features --> Shared[Composants et services partagés]
  Features --> Config[Configuration]
  Bridge --> Shared
  Bridge --> Unity[Expérience Unity]
  Results[ResultsManager] --> Storage[StorageService]
  Storage --> Local[localStorage du navigateur]
```

## Parcours et données

Le questionnaire avant crée un enregistrement avec un `sessionId` unique, un code lisible, le nom et les réponses. `ExperimentSession` reprend cet identifiant et ajoute les mesures de la visite. `SurveyFlow` rattache les réponses après au même enregistrement. `ResultsManager` remplace la ligne correspondante au lieu de créer une seconde session.

Les clés de stockage, les identifiants des questions, les champs exportés et les adresses des pages HTML sont conservés. Une réorganisation des fichiers ne nécessite donc pas de migration des réponses existantes.

Les modules de calcul reçoivent une liste et retournent des valeurs ; ils ne lisent pas directement le navigateur. Les filtres appliqués au tableau déterminent aussi les statistiques et les exports.

## Partie Unity

`Assets/Scripts` est déjà réparti en domaines :

- `Experience/` : déroulement de la visite, paramètres et pont web ;
- `Robot/` : guidage, détection, attention, sons et lumière ;
- `Navigation/` : carrefours, chemins, zones et sortie ;
- `Environment/` : ambiance, visibilité et transition jour/nuit ;
- `XR/` : déplacement du visiteur et contrôles ;
- `Debug/` : outils d’observation en jeu ;
- `Editor/` : construction de la scène et outils de compilation.

Les scripts historiques à la racine de `Assets/Scripts` restent à leur emplacement pour cette réorganisation web. Les scènes, ressources importées et fichiers `.meta` ne sont pas déplacés. Tout déplacement ultérieur d’une ressource Unity doit conserver son `.meta` et être vérifié dans l’éditeur.

## Publication

`web/site` est la source de l’interface. `scripts/sync-site.mjs` la copie dans `web-dist`, actualise `web/build-info.json` et vérifie l’export. Les blocs Unity existants sont conservés. Les chemins communs aux scripts sont définis dans `scripts/lib/site.mjs`.

`web/server/worker.mjs` reçoit les requêtes Cloudflare. `serve-asset.mjs` sert les fichiers ordinaires et reconstitue les ressources Unity à partir de `asset-manifest.json`. Ce serveur ne collecte pas les questionnaires : les réponses restent locales au navigateur.

`web/legacy/launcher` conserve l’ancien lanceur. Il n’est ni importé par l’application ni copié dans l’export.

## Vérification

`npm run check:architecture` vérifie les imports locaux, la syntaxe des modules, les liens des pages, les dépendances circulaires et les frontières entre pages, fonctionnalités et composants partagés. Les tests chargent également les modules réutilisables sans navigateur afin de détecter les exports manquants et les initialisations indésirables.

`npm run check` ajoute les tests fonctionnels et le contrôle de l’export. Une modification visuelle demande toujours une vérification dans le navigateur ; une modification C# demande une validation dans Unity.
