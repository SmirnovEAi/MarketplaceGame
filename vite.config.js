import { cpSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';
import { defineConfig } from 'vite';

export default defineConfig({
  base: './',
  plugins: [{
    name: 'publish-site-art',
    apply: 'build',
    config: () => ({ publicDir: false }),
    writeBundle(options) {
      const destination = resolve(options.dir, 'art');
      mkdirSync(destination, { recursive: true });
      cpSync('public/art', destination, { recursive: true });
    }
  }]
});
