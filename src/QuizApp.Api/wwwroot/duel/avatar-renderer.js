/**
 * Reusable Modular SVG Avatar Renderer (6 Layer + Bingkai Divisi) untuk Duel Otak.
 * Digunakan seragam di Avatar Builder, Lobby, Arena 6 Ronde, Daftar Teman, dan Hall of Fame Duel.
 */
(function (global) {
  'use strict';

  const SKIN_HEX = {
    porcelain: '#FDE2C8',
    warm_light: '#F5CBA7',
    golden: '#E5B285',
    tan: '#C68B59',
    caramel: '#A66A3E',
    chestnut: '#7E4B2A',
    espresso: '#56321B',
    mint_bot: '#A7F3D0'
  };

  const OUTFIT_HEX = {
    casual_blue: '#2563EB',
    blazer_navy: '#1E3A8A',
    hoodie_purple: '#7C3AED',
    lab_coat: '#F8FAFC',
    sweater_emerald: '#059669',
    jacket_orange: '#EA580C',
    batik_gold: '#B45309',
    sport_red: '#DC2626',
    turtleneck_dark: '#334155',
    cardigan_pink: '#DB2777'
  };

  const FRAME_STYLE = {
    default: { stroke: '#CBD5E1', stroke2: '#94A3B8', badge: '' },
    bronze: { stroke: '#CD7F32', stroke2: '#9A5B1A', badge: '' },
    silver: { stroke: '#CBD5E1', stroke2: '#64748B', badge: '' },
    gold: { stroke: '#FBBF24', stroke2: '#D97706', badge: '★' },
    diamond: { stroke: '#38BDF8', stroke2: '#0284C7', badge: '◆' },
    grandmaster: { stroke: '#C084FC', stroke2: '#EC4899', badge: '♛' }
  };

  let svgCounter = 0;

  function safeHex(val, fallback) {
    return /^#[0-9A-Fa-f]{6}$/.test(String(val || '')) ? val : fallback;
  }

  function renderBackHair(hair, hairColor) {
    switch (hair) {
      case 'wavy':
        return `<path d="M27 52 C22 76 26 98 34 108 L86 108 C94 98 98 76 93 52 C92 26 78 18 60 18 C42 18 28 26 27 52Z" fill="${hairColor}"/>`;
      case 'bob':
        return `<path d="M27 54 C24 72 28 88 38 92 L82 92 C92 88 96 72 93 54 C92 26 78 18 60 18 C42 18 28 26 27 54Z" fill="${hairColor}"/>`;
      case 'ponytail':
        return `<ellipse cx="90" cy="60" rx="13" ry="22" transform="rotate(-14 90 60)" fill="${hairColor}"/>
                <circle cx="84" cy="44" r="5" fill="#F43F5E"/>`;
      case 'bun':
        return `<circle cx="60" cy="18" r="13" fill="${hairColor}"/>
                <rect x="49" y="25" width="22" height="5" rx="2.5" fill="#F43F5E"/>`;
      case 'afro':
        return `<circle cx="60" cy="46" r="35" fill="${hairColor}"/>`;
      case 'hijab_classic':
      case 'hijab_modern':
        return `<path d="M24 54 C22 86 28 108 38 118 L82 118 C92 108 98 86 96 54 C96 24 80 14 60 14 C40 14 24 24 24 54Z" fill="${hairColor}"/>`;
      default:
        return '';
    }
  }

  function renderFrontHair(hair, hairColor) {
    switch (hair) {
      case 'bald':
        return `<ellipse cx="52" cy="34" rx="8" ry="3.5" fill="#FFFFFF" opacity="0.28"/>`;
      case 'short':
        return `<path d="M32 50 C32 28 45 20 60 20 C75 20 88 28 88 50 C84 37 74 34 60 35 C46 34 36 37 32 50Z" fill="${hairColor}"/>`;
      case 'spiky':
        return `<path d="M32 50 L30 34 L42 29 L46 16 L58 25 L66 14 L74 26 L88 22 L88 50 C82 38 72 35 60 35 C48 35 38 38 32 50Z" fill="${hairColor}"/>`;
      case 'curly':
        return `<g fill="${hairColor}">
                  <circle cx="38" cy="34" r="10"/><circle cx="50" cy="26" r="11"/>
                  <circle cx="63" cy="25" r="11"/><circle cx="76" cy="29" r="10"/>
                  <circle cx="85" cy="39" r="9"/><circle cx="34" cy="43" r="8"/>
                </g>`;
      case 'wavy':
      case 'bob':
      case 'ponytail':
      case 'bun':
        return `<path d="M32 50 C34 26 46 20 60 20 C74 20 86 26 88 50 C81 36 70 33 58 34 C46 35 38 38 32 50Z" fill="${hairColor}"/>`;
      case 'afro':
        return `<path d="M33 44 C40 31 50 28 60 28 C70 28 80 31 87 44 C82 36 72 35 60 35 C48 35 38 36 33 44Z" fill="${hairColor}"/>`;
      case 'hijab_classic':
        return `<path d="M27 56 C27 28 42 18 60 18 C78 18 93 28 93 56 C89 40 77 32 60 32 C43 32 31 40 27 56Z" fill="${hairColor}"/>
                <path d="M31 74 C38 92 48 98 60 98 C72 98 82 92 89 74 L94 114 L26 114 Z" fill="${hairColor}"/>
                <path d="M33 76 C42 90 50 94 60 94 C70 94 78 90 87 76" fill="none" stroke="#FFFFFF" stroke-width="2" opacity="0.3"/>`;
      case 'hijab_modern':
        return `<path d="M27 56 C27 28 42 18 60 18 C78 18 93 28 93 56 C89 41 78 33 60 33 C42 33 31 41 27 56Z" fill="${hairColor}"/>
                <path d="M32 76 C44 92 60 96 86 84 L92 114 L28 114 Z" fill="${hairColor}"/>
                <path d="M34 80 C48 90 66 90 86 80" fill="none" stroke="#FFFFFF" stroke-width="2.5" opacity="0.35"/>`;
      case 'cap':
        return `<path d="M30 46 C31 24 44 18 60 18 C76 18 89 24 90 46 Z" fill="${hairColor}"/>
                <path d="M26 45 C42 39 78 39 98 46 C96 51 84 52 72 49 C55 46 38 48 26 45Z" fill="${hairColor}" filter="brightness(0.86)"/>
                <circle cx="60" cy="31" r="4" fill="#FFFFFF" opacity="0.45"/>`;
      case 'beanie':
        return `<path d="M31 48 C31 24 44 17 60 17 C76 17 89 24 89 48 Z" fill="${hairColor}"/>
                <circle cx="60" cy="14" r="6" fill="${hairColor}"/>
                <rect x="29" y="40" width="62" height="10" rx="5" fill="${hairColor}" stroke="#FFFFFF" stroke-opacity="0.25" stroke-width="1.5"/>`;
      case 'scientist':
        return `<g fill="${hairColor}">
                  <circle cx="29" cy="48" r="10"/><circle cx="31" cy="37" r="9"/>
                  <circle cx="91" cy="48" r="10"/><circle cx="89" cy="37" r="9"/>
                  <path d="M44 26 Q60 16 76 26 Q60 24 44 26Z"/>
                </g>`;
      default:
        return `<path d="M32 50 C32 28 45 20 60 20 C75 20 88 28 88 50 C84 37 74 34 60 35 C46 34 36 37 32 50Z" fill="${hairColor}"/>`;
    }
  }

  function renderEyes(eyes) {
    switch (eyes) {
      case 'happy':
        return `<path d="M43 58 Q49 51 55 58" fill="none" stroke="#1E293B" stroke-width="3.2" stroke-linecap="round"/>
                <path d="M65 58 Q71 51 77 58" fill="none" stroke="#1E293B" stroke-width="3.2" stroke-linecap="round"/>`;
      case 'wink':
        return `<circle cx="49" cy="57" r="4.2" fill="#1E293B"/><circle cx="50.5" cy="55.5" r="1.4" fill="#FFFFFF"/>
                <path d="M65 57 Q71 52 77 57" fill="none" stroke="#1E293B" stroke-width="3.2" stroke-linecap="round"/>`;
      case 'focused':
        return `<path d="M42 50 L55 52" stroke="#1E293B" stroke-width="2.6" stroke-linecap="round"/>
                <path d="M78 50 L65 52" stroke="#1E293B" stroke-width="2.6" stroke-linecap="round"/>
                <circle cx="49" cy="57" r="4" fill="#1E293B"/><circle cx="71" cy="57" r="4" fill="#1E293B"/>
                <circle cx="50.2" cy="55.6" r="1.3" fill="#FFFFFF"/><circle cx="72.2" cy="55.6" r="1.3" fill="#FFFFFF"/>`;
      case 'sparkle':
        return `<circle cx="49" cy="57" r="4.8" fill="#1E293B"/><circle cx="71" cy="57" r="4.8" fill="#1E293B"/>
                <circle cx="47.5" cy="55" r="1.8" fill="#FFFFFF"/><circle cx="51" cy="58.8" r="1" fill="#FFFFFF"/>
                <circle cx="69.5" cy="55" r="1.8" fill="#FFFFFF"/><circle cx="73" cy="58.8" r="1" fill="#FFFFFF"/>`;
      case 'sleepy':
        return `<path d="M43 57 L55 57" stroke="#1E293B" stroke-width="2.8" stroke-linecap="round"/>
                <path d="M65 57 L77 57" stroke="#1E293B" stroke-width="2.8" stroke-linecap="round"/>
                <path d="M45 57 A4 4 0 0 0 53 57Z" fill="#1E293B"/>
                <path d="M67 57 A4 4 0 0 0 75 57Z" fill="#1E293B"/>`;
      case 'cool':
        return `<path d="M42 51 Q49 49 55 51" fill="none" stroke="#1E293B" stroke-width="2.4" stroke-linecap="round"/>
                <path d="M65 51 Q71 48 78 51" fill="none" stroke="#1E293B" stroke-width="2.4" stroke-linecap="round"/>
                <ellipse cx="49" cy="57" rx="4.4" ry="3.4" fill="#1E293B"/><ellipse cx="71" cy="57" rx="4.4" ry="3.4" fill="#1E293B"/>
                <circle cx="50.5" cy="56" r="1.2" fill="#FFFFFF"/><circle cx="72.5" cy="56" r="1.2" fill="#FFFFFF"/>`;
      case 'determined':
        return `<path d="M42 49 L55 53" stroke="#1E293B" stroke-width="3" stroke-linecap="round"/>
                <path d="M78 49 L65 53" stroke="#1E293B" stroke-width="3" stroke-linecap="round"/>
                <circle cx="49" cy="58" r="4.2" fill="#1E293B"/><circle cx="71" cy="58" r="4.2" fill="#1E293B"/>
                <circle cx="50.2" cy="56.5" r="1.3" fill="#FFFFFF"/><circle cx="72.2" cy="56.5" r="1.3" fill="#FFFFFF"/>`;
      default: // normal
        return `<circle cx="49" cy="57" r="4.2" fill="#1E293B"/><circle cx="71" cy="57" r="4.2" fill="#1E293B"/>
                <circle cx="50.4" cy="55.4" r="1.4" fill="#FFFFFF"/><circle cx="72.4" cy="55.4" r="1.4" fill="#FFFFFF"/>`;
    }
  }

  function renderMouth(mouth) {
    switch (mouth) {
      case 'grin':
        return `<path d="M48 71 Q60 82 72 71 Z" fill="#FFFFFF" stroke="#1E293B" stroke-width="2.2" stroke-linejoin="round"/>`;
      case 'laugh':
        return `<path d="M47 70 Q60 85 73 70 Z" fill="#E11D48" stroke="#1E293B" stroke-width="2.2"/>
                <path d="M51 71 L69 71 L67 74 L53 74 Z" fill="#FFFFFF"/>`;
      case 'calm':
        return `<path d="M53 73 Q60 75 67 73" fill="none" stroke="#1E293B" stroke-width="2.6" stroke-linecap="round"/>`;
      case 'surprised':
        return `<ellipse cx="60" cy="74" rx="4.5" ry="5.5" fill="#991B1B" stroke="#1E293B" stroke-width="2"/>`;
      case 'smirk':
        return `<path d="M51 74 Q62 76 71 69" fill="none" stroke="#1E293B" stroke-width="2.8" stroke-linecap="round"/>`;
      case 'whistle':
        return `<circle cx="62" cy="74" r="3.2" fill="#1E293B"/>`;
      case 'cat':
        return `<path d="M50 72 Q55 77 60 72 Q65 77 70 72" fill="none" stroke="#1E293B" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"/>`;
      default: // smile
        return `<path d="M50 71 Q60 79 70 71" fill="none" stroke="#1E293B" stroke-width="2.8" stroke-linecap="round"/>`;
    }
  }

  function renderAccessory(acc) {
    switch (acc) {
      case 'glasses':
        return `<g fill="none" stroke="#0F172A" stroke-width="2.4">
                  <rect x="38" y="50" width="20" height="14" rx="4" fill="#FFFFFF" fill-opacity="0.22"/>
                  <rect x="62" y="50" width="20" height="14" rx="4" fill="#FFFFFF" fill-opacity="0.22"/>
                  <line x1="58" y1="56" x2="62" y2="56"/>
                  <line x1="33" y1="55" x2="38" y2="55"/><line x1="82" y1="55" x2="87" y2="55"/>
                </g>`;
      case 'sunglasses':
        return `<g>
                  <rect x="37" y="50" width="21" height="14" rx="4" fill="#0F172A"/>
                  <rect x="62" y="50" width="21" height="14" rx="4" fill="#0F172A"/>
                  <line x1="58" y1="55" x2="62" y2="55" stroke="#0F172A" stroke-width="3"/>
                  <line x1="40" y1="53" x2="46" y2="53" stroke="#38BDF8" stroke-width="2" stroke-linecap="round" opacity="0.7"/>
                  <line x1="65" y1="53" x2="71" y2="53" stroke="#38BDF8" stroke-width="2" stroke-linecap="round" opacity="0.7"/>
                </g>`;
      case 'headphones':
        return `<g>
                  <path d="M27 56 C27 25 42 15 60 15 C78 15 93 25 93 56" fill="none" stroke="#1E293B" stroke-width="5" stroke-linecap="round"/>
                  <rect x="22" y="48" width="10" height="20" rx="5" fill="#4F46E5" stroke="#1E293B" stroke-width="2"/>
                  <rect x="88" y="48" width="10" height="20" rx="5" fill="#4F46E5" stroke="#1E293B" stroke-width="2"/>
                </g>`;
      case 'ribbon':
        return `<g transform="translate(76, 22) rotate(14)">
                  <polygon points="0,0 -11,-7 -11,7" fill="#EC4899"/>
                  <polygon points="0,0 11,-7 11,7" fill="#EC4899"/>
                  <circle cx="0" cy="0" r="3.5" fill="#F43F5E"/>
                </g>`;
      case 'mustache':
        return `<path d="M47 68 Q53 63 60 67 Q67 63 73 68 Q67 72 60 69 Q53 72 47 68Z" fill="#334155"/>`;
      case 'crown':
        return `<g>
                  <path d="M39 27 L43 11 L52 20 L60 7 L68 20 L77 11 L81 27 Z" fill="#FBBF24" stroke="#B45309" stroke-width="2" stroke-linejoin="round"/>
                  <circle cx="60" cy="19" r="2.6" fill="#EF4444"/>
                  <circle cx="48" cy="22" r="2" fill="#38BDF8"/>
                  <circle cx="72" cy="22" r="2" fill="#38BDF8"/>
                </g>`;
      case 'cyber_visor':
        return `<g>
                  <path d="M34 51 L86 51 L83 63 L64 63 L60 59 L56 63 L37 63 Z" fill="#06B6D4" fill-opacity="0.82" stroke="#0E7490" stroke-width="2"/>
                  <line x1="40" y1="56" x2="80" y2="56" stroke="#ECFEFF" stroke-width="2" stroke-linecap="round"/>
                </g>`;
      default:
        return '';
    }
  }

  function renderOutfit(outfit) {
    const fill = OUTFIT_HEX[outfit] || '#2563EB';
    let detail = '';
    if (outfit === 'blazer_navy') {
      detail = `<polygon points="52,92 60,108 68,92" fill="#FFFFFF"/>
                <polygon points="58,95 60,109 62,95" fill="#EF4444"/>`;
    } else if (outfit === 'lab_coat') {
      detail = `<polygon points="51,92 60,112 69,92" fill="#38BDF8"/>
                <line x1="60" y1="108" x2="60" y2="120" stroke="#CBD5E1" stroke-width="2"/>`;
    } else if (outfit === 'batik_gold') {
      detail = `<path d="M36 104 L46 98 L56 104 L66 98 L76 104 L86 98" fill="none" stroke="#FDE68A" stroke-width="2.2" opacity="0.85"/>
                <circle cx="60" cy="110" r="3" fill="#FDE68A" opacity="0.85"/>`;
    } else if (outfit === 'hoodie_purple') {
      detail = `<line x1="53" y1="95" x2="53" y2="112" stroke="#EDE9FE" stroke-width="2.2" stroke-linecap="round"/>
                <line x1="67" y1="95" x2="67" y2="112" stroke="#EDE9FE" stroke-width="2.2" stroke-linecap="round"/>`;
    } else if (outfit === 'sport_red') {
      detail = `<path d="M48 92 Q60 100 72 92" fill="none" stroke="#FFFFFF" stroke-width="3"/>`;
    }
    return `<path d="M24 120 C25 97 40 90 60 90 C80 90 95 97 96 120 Z" fill="${fill}" stroke="#0F172A" stroke-opacity="0.12" stroke-width="1.5"/>${detail}`;
  }

  function renderSvg(config, size = 64, extraClass = '') {
    const cfg = config || {};
    const skin = SKIN_HEX[cfg.skin] || SKIN_HEX.warm_light;
    const hair = cfg.hair || 'short';
    const hairColor = safeHex(cfg.hairColor, '#1E293B');
    const eyes = cfg.eyes || 'normal';
    const mouth = cfg.mouth || 'smile';
    const accessory = cfg.accessory || 'none';
    const outfit = cfg.outfit || 'casual_blue';
    const bgColor = safeHex(cfg.bgColor, '#DBEAFE');
    const frameKey = FRAME_STYLE[cfg.frame] ? cfg.frame : 'default';
    const frame = FRAME_STYLE[frameKey];

    const uid = `av_${++svgCounter}`;
    const isHijab = hair === 'hijab_classic' || hair === 'hijab_modern';

    const frameBadge = frame.badge
      ? `<circle cx="100" cy="100" r="14" fill="${frame.stroke2}" stroke="#FFFFFF" stroke-width="2.2"/>
         <text x="100" y="105" text-anchor="middle" font-size="13" fill="#FFFFFF" font-weight="bold">${frame.badge}</text>`
      : '';

    return `<svg class="duel-avatar-svg ${extraClass}" width="${size}" height="${size}" viewBox="0 0 120 120" xmlns="http://www.w3.org/2000/svg" role="img" aria-label="Avatar Pemain">
      <defs>
        <clipPath id="${uid}_clip"><circle cx="60" cy="60" r="53"/></clipPath>
        <linearGradient id="${uid}_frame" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0%" stop-color="${frame.stroke}"/>
          <stop offset="100%" stop-color="${frame.stroke2}"/>
        </linearGradient>
      </defs>
      <circle cx="60" cy="60" r="56" fill="url(#${uid}_frame)"/>
      <g clip-path="url(#${uid}_clip)">
        <rect width="120" height="120" fill="${bgColor}"/>
        <circle cx="26" cy="24" r="18" fill="#FFFFFF" opacity="0.22"/>
        <circle cx="96" cy="96" r="24" fill="#FFFFFF" opacity="0.16"/>
        ${renderBackHair(hair, hairColor)}
        ${renderOutfit(outfit)}
        <rect x="52" y="79" width="16" height="16" rx="6" fill="${skin}"/>
        ${isHijab ? '' : `<circle cx="33" cy="60" r="6" fill="${skin}"/><circle cx="87" cy="60" r="6" fill="${skin}"/>`}
        <ellipse cx="60" cy="58" rx="27" ry="30" fill="${skin}"/>
        <ellipse cx="42" cy="66" rx="4.5" ry="2.6" fill="#FB7185" opacity="0.32"/>
        <ellipse cx="78" cy="66" rx="4.5" ry="2.6" fill="#FB7185" opacity="0.32"/>
        ${renderEyes(eyes)}
        ${renderMouth(mouth)}
        ${renderFrontHair(hair, hairColor)}
        ${renderAccessory(accessory)}
      </g>
      <circle cx="60" cy="60" r="55" fill="none" stroke="url(#${uid}_frame)" stroke-width="5"/>
      ${frameBadge}
    </svg>`;
  }

  global.AvatarRenderer = {
    renderSvg,
    SKIN_HEX,
    OUTFIT_HEX,
    FRAME_STYLE
  };
})(window);
