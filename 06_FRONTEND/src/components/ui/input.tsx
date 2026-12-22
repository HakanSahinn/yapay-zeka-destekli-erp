import * as React from "react"
import { cn } from "@/lib/utils"

function Input({ className, type, ...props }: React.ComponentProps<"input">) {
  return (
    <input
      type={type}
      data-slot="input"
      className={cn(
        "h-10 w-full min-w-0 rounded-md border border-input bg-white px-3 text-sm font-normal text-ink transition-colors placeholder:text-ink-3 hover:border-control-hover disabled:cursor-not-allowed disabled:opacity-60 max-sm:h-11",
        className
      )}
      {...props}
    />
  )
}

export { Input }
