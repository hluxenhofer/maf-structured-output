import { Suspense } from "react";
import { Providers } from "./providers";
import "@copilotkit/react-core/v2/styles.css";
import './globals.css';

export default function RootLayout({ children }: {children: React.ReactNode}) {
  return (
    <html lang="en">
      <body>
        <Suspense>
          <Providers>{children}</Providers>
        </Suspense>
      </body>
    </html>
  );
}