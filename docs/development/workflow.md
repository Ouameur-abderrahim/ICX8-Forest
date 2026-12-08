# Travailler dans le projet

Les commandes ci-dessous se lancent depuis la racine du dépôt.

## Choisir le bon emplacement

- Nouvelle page : HTML dans `web/site`, point d’entrée dans `src/pages`.
- Règle liée à la visite : `src/features/experiment`.
- Question ou validation : `src/features/questionnaire`.
- Statistique, filtre ou format d’export : `src/features/results`.
- Composant utilisé par plusieurs écrans : `src/shared/ui`.
- Communication avec le moteur : `src/integrations/unity`.
- Route du serveur ou distribution des fichiers : `web/server`.
- Test d’une règle : `tests/unit`. Test entre modules ou du service HTTP : `tests/integration`.

## Conventions

Le JavaScript utilise les modules ES, des imports relatifs explicites et une indentation de deux espaces. Les classes et composants utilisent PascalCase ; les fonctions et variables utilisent camelCase. Les fonctions de calcul reçoivent leurs données en paramètres et ne lisent pas le DOM. Les commentaires expliquent une règle ou une contrainte plutôt que de paraphraser chaque ligne.

Les textes affichés et la documentation sont en français. Les noms techniques existants restent en anglais pour garder une convention cohérente. Les paramètres du protocole restent dans `config` et les questions dans `features/questionnaire/questions.js`.

## Modifier l’interface

1. Modifier les sources dans `web/site`.
2. Exécuter `npm run site:sync`.
3. Exécuter `npm run check`.
4. Lancer `npm run dev` et vérifier les écrans concernés, sur ordinateur et mobile si la présentation change.
5. Inclure les sources, les tests et la version synchronisée de `web-dist` dans le même commit.

Les fichiers de `web-dist` sont générés. Une correction directe dans ce dossier serait écrasée à la synchronisation suivante.

## Modifier Unity

Ouvrir la racine du projet avec la version déclarée dans `ProjectSettings/ProjectVersion.txt`. Tester la scène dans l’éditeur avant de reconstruire l’export. Conserver les fichiers `.meta` associés aux ressources. Fermer Unity avant une compilation en ligne de commande avec `npm run web:build`.

La recompilation n’est pas nécessaire pour un changement de questionnaire, de tableau de bord ou de style web.

## Avant une publication

Vérifier le parcours complet : choix du groupe, questionnaire avant, entrée dans la forêt, fin de la visite, questionnaire après, fiche et export. `index.html?simulate=1` permet de vérifier le parcours web sans Unity, mais ne remplace pas un essai du moteur.

`npm run deploy` publie sur Cloudflare. `npx wrangler deploy --dry-run` prépare le Worker sans le publier. Voir [le guide de déploiement](deployment.md) pour les détails.
