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
