// Pixel avatar renderer: a 12x12 grid. Framework-free; adapt it to the project's stack.
// Returns an array of 144 colors (row by row). 'transparent' means an empty cell.

export const AVATAR_PALETTES = {
  skin:  ['#FFDBB5', '#F2B48C', '#D9A066', '#C68642', '#8D5524', '#5C3A1E', '#7BD389', '#7FB2FF'],
  hair:  ['#1A1A1A', '#5B3A29', '#E8B53A', '#E85D3A', '#FF5D8F', '#3EE6C1', '#8E7CFF', '#F4F1FF'],
  shirt: ['#FF5D8F', '#FFD23F', '#3EE6C1', '#8E7CFF', '#FF9F43', '#4D9DFF', '#F4F1FF', '#2B2B2B'],
  hairStyle: ['short', 'long', 'mohawk'],
  hat: ['none', 'cap', 'crown'],
};

export const DEFAULT_AVATAR = {
  skin: '#F2B48C', hair: '#5B3A29', shirt: '#FF5D8F', hairStyle: 'short', hat: 'none',
};

export function avatarCells(a = DEFAULT_AVATAR) {
  const rows = [
    '............',
    '............',
    '...HHHHHH...',
    '..HHHHHHHH..',
    '..HSSSSSSH..',
    '..SSESSESS..',
    '..SSSSSSSS..',
    '..SSSMMSSS..',
    '...SSSSSS...',
    '....TTTT....',
    '..TTTTTTTT..',
    '.TTTTTTTTTT.',
  ];
  if (a.hairStyle === 'long') {
    rows[4] = '.HHSSSSSSHH.'; rows[5] = '.HSSESSESSH.'; rows[6] = '.HSSSSSSSSH.';
    rows[7] = '.HSSSMMSSSH.'; rows[8] = '.HHSSSSSSHH.';
  }
  if (a.hairStyle === 'mohawk') { rows[0] = '.....HH.....'; rows[1] = '....HHHH....'; }
  if (a.hat === 'cap')   { rows[1] = '...CCCCCC...'; rows[2] = '..CCCCCCCC..'; rows[3] = '..CCCCCCCCCC'; }
  if (a.hat === 'crown') { rows[0] = '..K..KK..K..'; rows[1] = '..KKKKKKKK..'; rows[2] = '..KKKKKKKK..'; }
  const col = {
    '.': 'transparent', H: a.hair, S: a.skin, E: '#0D0D1F', M: '#C2385B',
    T: a.shirt, C: '#3EE6C1', K: '#FFD23F',
  };
  return rows.join('').split('').map((ch) => col[ch]);
}

// Example DOM render: a CSS grid of divs. A <canvas> with fillRect also works and is cheaper
// when there are many avatars on screen; use imageRendering: 'pixelated' if you scale a canvas.
export function renderAvatar(el, avatar, px = 8) {
  el.innerHTML = '';
  el.setAttribute('role', 'img');
  el.setAttribute('aria-label', 'Player avatar');
  Object.assign(el.style, { display: 'grid', gridTemplateColumns: `repeat(12, ${px}px)` });
  for (const c of avatarCells(avatar)) {
    const d = document.createElement('div');
    d.style.cssText = `width:${px}px;height:${px}px;background:${c}`;
    el.appendChild(d);
  }
}
