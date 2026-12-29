const paths = {
  paw: 'M12 12.5c2.5 0 5 3 5 5.2 0 1.7-1.4 2.3-2.6 2.3s-1.4-.6-2.4-.6-1.2.6-2.4.6S7 19.4 7 17.7c0-2.2 2.5-5.2 5-5.2zM4 11a1.5 2 0 1 0 3 0 1.5 2 0 1 0-3 0zM8 6a1.5 2 0 1 0 3 0 1.5 2 0 1 0-3 0zM13 6a1.5 2 0 1 0 3 0 1.5 2 0 1 0-3 0zM17 11a1.5 2 0 1 0 3 0 1.5 2 0 1 0-3 0z',
  home: 'M3 11l9-7 9 7M5 10v10h5v-6h4v6h5V10',
  calendar: 'M4 6h16v14H4zM4 10h16M8 3v4M16 3v4',
  search: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM20 20l-4-4',
  owners: 'M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM2 21c0-4 3-6 7-6s7 2 7 6M16 3.5a4 4 0 0 1 0 7M18 15c2.5.8 4 2.8 4 6',
  services: 'M9 3h6v3H9zM9 5H5v16h14V5h-4M9 14h6M12 11v6',
  medications: 'M10.5 3.5a4.95 4.95 0 0 1 7 7l-7 7a4.95 4.95 0 0 1-7-7zM7 7l7 7',
  employees: 'M4 7h16v13H4zM9 7V4h6v3M4 12h16',
  plus: 'M12 5v14M5 12h14',
  signOut: 'M14 4H5v16h9M10 12h11M17 8l4 4-4 4',
  print: 'M7 9V3h10v6M7 18H4V9h16v9h-3M7 14h10v7H7z',
  invoice: 'M6 3h12v18l-3-2-3 2-3-2-3 2zM9 8h6M9 12h6',
}

export type IconName = keyof typeof paths

/** Decorative only: it adds no text, so names of links and buttons stay as written. */
function Icon({ name }: { name: IconName }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d={paths[name]} />
    </svg>
  )
}

export default Icon
