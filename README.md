# Forest Guide XR — ICX8

## Description du projet

Forest Guide XR — ICX8 est un projet expérimental développé avec Unity pour étudier la confiance et les interactions entre un visiteur et un robot-guide dans une forêt virtuelle. Le participant explore l’environnement et peut suivre le robot pour rejoindre la sortie. L’étude compare trois conditions de signalisation du robot : sans lumière, avec une lumière blanche et avec une lumière colorée.

Une interface web accompagne le parcours : elle recueille le nom du visiteur et ses réponses à un questionnaire avant la visite, enregistre les mesures de l’expérience, puis propose un questionnaire après la visite. Un tableau de bord rassemble les réponses et les mesures par session, permet de comparer les groupes et calcule les statistiques sur les données sélectionnées. Les résultats peuvent être exportés en CSV ou en JSON.

Le projet sera connecté au CAVE de l’UTC afin de proposer cette expérience dans un environnement immersif et d’y mener les sessions de l’étude. Cette connexion constitue une prochaine étape du projet : l’adaptation au dispositif et sa validation sur place restent à réaliser.

La version actuelle est une version de test. Les réponses et les mesures sont conservées dans le navigateur du poste utilisé. Les exports CSV et JSON permettent de récupérer la collecte.


## Démarrer l’interface

Prérequis : Node.js 22 ou supérieur. La version d’Unity à utiliser est indiquée dans ProjectSettings/ProjectVersion.txt ; Unity est nécessaire uniquement pour modifier ou recompiler la scène.

Depuis la racine du dépôt :

npm ci
npm run site:sync
npm run dev

Ouvrir l’adresse locale affichée par Wrangler. Le Worker reconstitue les fichiers Unity découpés ; un serveur statique simple ne suffit pas pour vérifier la visite complète. Pour tester les questionnaires sans charger Unity, ajouter ?simulate=1 à l’adresse de l’accueil.

## Commandes

| Commande | Utilisation |
|---|---|
| npm run dev | Lancer le site et le Worker localement |
| npm run site:sync | Actualiser web-dist après une modification de l’interface |
| npm test | Exécuter les tests unitaires et d’intégration |
| npm run check:architecture | Vérifier les imports, les liens, la syntaxe et les dépendances circulaires |
| npm run check | Vérifier l’architecture, les tests et l’intégrité de l’export |
| npm run web:build | Recompiler Unity et préparer l’export web |
| npm run web:prepare | Préparer un export Unity déjà compilé |
| npm run deploy | Publier l’export sur Cloudflare |

## Documentation

- Architecture et responsabilités
- Organisation du travail et conventions
- Déploiement web
- Configuration de la scène
- Communication Unity et navigateur
- Questionnaire et calcul des statistiques
