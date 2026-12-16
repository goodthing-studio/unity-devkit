// ud sheet <out.png> <img…> [--cols 3] [--width 640] [--titles "a,b,c"] — contact sheet via ffmpeg (title strip above each image)
'use strict';
const { spawnSync } = require('child_process');
const fs = require('fs'), path = require('path');

module.exports = function (args, opt) {
  const vals = new Set(['--cols', '--width', '--titles'].map(k => opt(k.slice(2))).filter(Boolean));
  const files = args.filter(a => !a.startsWith('--') && !vals.has(a));
  const outFile = files.shift();
  if (!outFile || !files.length) { console.error('ud sheet <out.png> <a.png> <b.png> … [--cols 3] [--width 640] [--titles "x,y"]'); process.exit(1); }
  const cols = +(opt('cols') || Math.min(3, files.length)), w = +(opt('width') || 640);
  const titles = opt('titles') ? opt('titles').split(',') : files.map(f => path.basename(f, path.extname(f)));
  // titles need ffmpeg's drawtext (built with freetype); Homebrew's default ffmpeg may lack it — then the sheet has no titles
  const hasDrawtext = / drawtext /.test(spawnSync('ffmpeg', ['-hide_banner', '-filters'], { encoding: 'utf8' }).stdout || '');
  const font = hasDrawtext && ['/System/Library/Fonts/Hiragino Sans GB.ttc', '/System/Library/Fonts/STHeiti Medium.ttc'].find(f => fs.existsSync(f));
  if (!hasDrawtext) console.error('(ffmpeg has no drawtext filter: sheet without titles; order = arguments, left to right)');
  // probe aspect of the first image so every tile has the same size
  const pr = spawnSync('ffprobe', ['-v', 'error', '-select_streams', 'v:0', '-show_entries', 'stream=width,height', '-of', 'csv=p=0', files[0]], { encoding: 'utf8' });
  const [iw, ih] = pr.stdout.trim().split(',').map(Number);
  const h = Math.round(w * ih / iw / 2) * 2, th = 34;
  const inputs = [], filters = [];
  files.forEach((f, i) => {
    inputs.push('-i', f);
    const t = (titles[i] || '').replace(/[:'\\%]/g, ' ');
    filters.push(`[${i}:v]scale=${w}:${h}:force_original_aspect_ratio=decrease,pad=${w}:${h}:(ow-iw)/2:(oh-ih)/2:color=0x222222,pad=${w}:${h + th}:0:${th}:color=0x111111` +
      (font ? `,drawtext=fontfile='${font}':text='${t}':fontcolor=white:fontsize=20:x=10:y=7` : '') + `[t${i}]`);
  });
  const n = files.length, rows = Math.ceil(n / cols);
  // fill the last row with blanks so xstack gets a full grid
  for (let i = n; i < rows * cols; i++) { filters.push(`color=c=0x111111:s=${w}x${h + th}:d=1[t${i}]`); }
  const layout = []; for (let i = 0; i < rows * cols; i++) layout.push(`${(i % cols) * w}_${Math.floor(i / cols) * (h + th)}`);
  const all = []; for (let i = 0; i < rows * cols; i++) all.push(`[t${i}]`);
  filters.push(`${all.join('')}xstack=inputs=${rows * cols}:layout=${layout.join('|')}[out]`);
  const r = spawnSync('ffmpeg', ['-y', '-v', 'error', ...inputs, '-filter_complex', filters.join(';'), '-map', '[out]', '-frames:v', '1', outFile], { encoding: 'utf8' });
  if (r.status) { console.error(r.stderr); process.exit(1); }
  console.log(path.resolve(outFile));
};
