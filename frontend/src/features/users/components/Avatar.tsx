import { useLayoutEffect, useRef, useState } from "react";

interface Props {
  name: string;
  image: Blob | null;
}

function initialsOf(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean);
  const first = words[0]?.[0] ?? "";
  const last = words.length > 1 ? words[words.length - 1][0] : "";
  return (first + last).toUpperCase();
}

function Photo({ image, onError }: { image: Blob; onError: () => void }) {
  const imageRef = useRef<HTMLImageElement>(null);

  useLayoutEffect(() => {
    const url = URL.createObjectURL(image);
    imageRef.current?.setAttribute("src", url);
    return () => URL.revokeObjectURL(url);
  }, [image]);

  return <img ref={imageRef} className="avatar" alt="Sua foto de perfil" onError={onError} />;
}

export function Avatar({ name, image }: Props) {
  const [broken, setBroken] = useState<Blob | null>(null);

  if (image && image !== broken) {
    return <Photo image={image} onError={() => setBroken(image)} />;
  }

  return (
    <span className="avatar avatar--initials" aria-hidden="true">
      {initialsOf(name)}
    </span>
  );
}
