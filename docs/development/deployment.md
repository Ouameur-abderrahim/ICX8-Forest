# Déployer ICX8 Forest sur Cloudflare

Le dépôt contient les sources Unity **et** leur export jouable dans `web-dist/`.
Cloudflare sert cet export ; son environnement de build ne compile pas les fichiers Unity.

## Configuration Cloudflare Workers Builds

- Dépôt : `Ouameur-abderrahim/ICX8-Forest`
- Branche de production : `forest-castle-guide`
- Dossier racine : `/` (racine du dépôt)
- Commande de build : `npm run build`
- Commande de déploiement : `npx wrangler deploy`
- Nom du Worker : `icx8-forest` (adapter `name` dans `wrangler.jsonc` si le Worker existant porte un autre nom).

La configuration `wrangler.jsonc` indique explicitement `web-dist/` comme répertoire
des fichiers statiques. `npm run build` vérifie l'intégrité de l'export déjà compilé.
La même vérification est exécutée par Wrangler avant chaque déploiement.
Il ne faut pas sélectionner `main` tant que cette branche ne contient pas la version web.

## Interface web (sélection G1 / G2 / G3)

`web/site/` contient l'interface (HTML, CSS, JavaScript en modules ES, sans framework) :

- `index.html` : accueil « version de test » et sélection de la condition ;
- `questionnaire.html?group=G1|G2|G3` : nom du visiteur et questionnaire avant ;
- `experience.html?group=G1|G2|G3` : charge le build Unity, transmet le groupe et mesure la session
  (`&simulate=1` remplace Unity par un curseur de distance, pour les démonstrations et la recette) ;
- `questionnaire.html?phase=after&session=<id>` : questionnaire après la visite ;
- `results.html` : tableau de collecte, fiches individuelles, statistiques filtrées et exports JSON/CSV.

La visite nécessite un questionnaire avant enregistré. Son lien contient `participant=<id>` pour relier les deux questionnaires et les mesures. Les accès directs à la visite repassent par le questionnaire si cet identifiant manque. Pour une recette sans Unity, ouvrir `index.html?simulate=1` : le parcours conserve le marquage simulation.

Voir [le protocole de test](../study/questionnaire.md) pour les champs, calculs et limites du stockage.

Le lecteur Unity d'origine reste publié sous `play.html`. Après une modification de l'interface seule :

```sh
npm run site:sync   # copie web/site dans web-dist sans toucher au build Unity, puis vérifie
npm test
```

`npm run web:prepare` (après une nouvelle compilation Unity) copie aussi `web/site/`.
L'ancien écran `web/legacy/launcher/` est conservé dans le dépôt mais n'est plus publié.

## Mettre à jour le jeu

Sur une machine avec Unity **6000.3.25f1**, une licence Unity active et le module
**Web Build Support** installé :

```sh
npm ci
npm run web:build
npm test
npx wrangler deploy --dry-run
git add Assets/Scripts/Editor/ICX8WebBuild.cs Assets/Scripts/Editor/ICX8WebBuild.cs.meta web-dist web
git commit -m "Update playable forest web build"
git push origin forest-castle-guide
```

La compilation utilise uniquement la scène principale de la forêt. Le journal est
`Logs/WebGLBuild.log`. Fermer ce projet dans Unity avant la commande pour libérer son verrou.
Sur une autre installation, définir `UNITY_EDITOR` avec le chemin de l'exécutable Unity.
Les options temporaires de compression et de mémoire sont rétablies après l'export.

On peut aussi lancer **Tools > Forest Scenario > Build Web Version** dans Unity,
puis `npm run web:prepare`. Le dossier brut `Build/WebGL/` est ignoré par Git.
Il faut régénérer et commiter `web-dist/` et `web/*.json` après chaque changement du jeu.

## Fichiers volumineux et compression

Cloudflare Workers Static Assets limite chaque fichier à 25 Mio.
Le script de préparation découpe les gros fichiers en blocs de 20 Mio, stockés
dans `web-dist/_chunks/`. Le Worker les transmet dans l'ordre, sous l'URL attendue
par Unity, sans charger le fichier entier en mémoire. Les sommes SHA-256 sont
vérifiées avant le déploiement. Aucun bucket R2 ni secret supplémentaire n'est requis.

L'export utilise Gzip avec **Decompression Fallback**. Unity décompresse donc les
fichiers `.unityweb` lui-même ; ne pas ajouter d'en-tête `Content-Encoding: gzip`
à ces fichiers. Les fichiers inexistants renvoient une erreur 404, jamais `index.html`.

Pour vérifier localement : `npm run dev`, puis ouvrir l'adresse affichée par Wrangler.
Le navigateur doit prendre en charge WebGL 2. Le build web reprend les commandes
clavier/souris, manette et tactiles du jeu ; ce n'est pas un export WebXR pour casque.

Références :
- https://developers.cloudflare.com/workers/static-assets/binding/
- https://developers.cloudflare.com/workers/platform/limits/
- https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/webgl/building-distribution/deploying

## Lien de test rapide depuis le Mac (sans hébergement)

Pour partager le jeu tout de suite, sans déploiement : le Mac sert l'export brut
et un tunnel public lui donne une adresse `https://…`. Aucun compte n'est nécessaire.

```sh
# Terminal 1 : servir l'export Unity (Build/WebGL/, produit par npm run web:build)
cd Build/WebGL
python3 -m http.server 8080 --bind 127.0.0.1

# Terminal 2 : ouvrir le tunnel (brew install cloudflared)
cloudflared tunnel --no-autoupdate --url http://localhost:8080
```

`cloudflared` affiche une adresse `https://<mots>.trycloudflare.com` à envoyer aux testeurs.

- Le lien ne fonctionne que tant que le Mac reste allumé, sans veille, et que les deux
  commandes tournent. Chaque relance du tunnel donne une nouvelle adresse.
- Sur le Mac lui-même, l'adresse peut mettre quelques minutes à s'ouvrir (cache DNS local) ;
  tester depuis un autre appareil, par exemple un téléphone en 4G.
- Le lien est public, mais seul le dossier `Build/WebGL/` est exposé.
- Éviter le tunnel gratuit `localhost.run` : il bride puis coupe le téléchargement
  des 230 Mio du fichier de données.
- Arrêter avec Ctrl+C dans les deux terminaux à la fin du test.
