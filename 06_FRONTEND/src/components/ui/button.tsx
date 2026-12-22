import * as React from "react"
import { cva, type VariantProps } from "class-variance-authority"
import { cn } from "@/lib/utils"
import { Slot } from "radix-ui"

const buttonVariants = cva(
  "inline-flex shrink-0 items-center justify-center gap-2 rounded-md border text-sm font-semibold whitespace-nowrap transition-colors disabled:cursor-not-allowed disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0 [&_svg:not([class*='size-'])]:size-[17px]",
  {
    variants: {
      variant: {
        default: "border-brand bg-brand text-white hover:border-brand-dark hover:bg-brand-dark",
        destructive: "border-bad bg-bad text-white hover:bg-[#93190f]",
        outline: "border-control bg-white text-ink hover:border-control-hover hover:bg-accent",
        secondary: "border-transparent bg-brand-soft text-brand-dark hover:bg-[#dce7f5]",
        ghost: "border-transparent text-ink-2 hover:bg-canvas hover:text-ink",
        link: "border-transparent px-0 text-brand hover:underline",
      },
      size: {
        default: "h-10 px-4 max-sm:h-11",
        sm: "h-[34px] gap-1.5 px-3 text-[13.5px] max-sm:h-11 [&_svg:not([class*='size-'])]:size-[15px]",
        icon: "size-10 max-sm:size-11",
        "icon-sm": "size-[34px] max-sm:size-11 [&_svg:not([class*='size-'])]:size-[15px]",
      },
    },
    defaultVariants: {
      variant: "default",
      size: "default",
    },
  }
)

function Button({
  className,
  variant = "default",
  size = "default",
  asChild = false,
  ...props
}: React.ComponentProps<"button"> &
  VariantProps<typeof buttonVariants> & {
    asChild?: boolean
  }) {
  const Comp = asChild ? Slot.Root : "button"

  return (
    <Comp
      data-slot="button"
      data-variant={variant}
      data-size={size}
      className={cn(buttonVariants({ variant, size, className }))}
      {...props}
    />
  )
}

export { Button, buttonVariants }
