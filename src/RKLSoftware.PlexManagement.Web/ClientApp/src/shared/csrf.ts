export function antiForgeryHeaders(): HeadersInit {
  const input = document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null;
  const token = input ? input.value : '';
  return { RequestVerificationToken: token };
}
